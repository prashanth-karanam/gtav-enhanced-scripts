using System;
using System.Collections.Generic;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;

/// <summary>
/// Prevents Metro / linked-MLO interiors from unloading into void (by avoiding destructive
/// REFRESH_INTERIOR / premature UNPIN_INTERIOR calls on ready portals), pre-loads exact
/// DLC interior IPLs for custom buildings, guards NPCs against floor collapse, and rescues
/// players from unloaded interior voids without calling ON_ENTER_MP globally.
/// </summary>
public class InteriorStabilityFix : Script
{
    private const float VoidZHardFloor = -120.0f;
    private const float UndergroundVoidZ = -25.0f;
    private const float TeleportDetectDist = 8.0f;
    private const int InteriorStreamTimeoutMs = 2500;
    private const int PedStabilizeWindowMs = 4500;
    private const int MaxPedFreezeMs = 1500;
    private const int PinKeepMinMs = 6000;
    private const float PinUnpinDist = 75.0f;
    private const int MaxTrackedPins = 3;

    private struct PinnedEntry
    {
        public int InteriorId;
        public Vector3 Origin;
        public int PinnedAtMs;
    }

    private struct IplRegion
    {
        public string Name;
        public Vector3 Center;
        public float Radius;
        public bool UndergroundOnly;
        public string[] Ipls;
        public bool EnsureUnlocked;

        public IplRegion(string name, float x, float y, float z, float radius, bool undergroundOnly, bool ensureUnlocked, params string[] ipls)
        {
            Name = name;
            Center = new Vector3(x, y, z);
            Radius = radius;
            UndergroundOnly = undergroundOnly;
            EnsureUnlocked = ensureUnlocked;
            Ipls = ipls;
        }
    }

    private static readonly IplRegion[] CustomRegions = new[]
    {
        // OpenWorldInteriors typo-affected & missing IPL locations
        new IplRegion("ExecWarehouseS", 1096.4f, -3099.5f, -38.0f, 65.0f, true, true,
            "ex_exec_warehouse_placement", "ex_exec_warehouse_placement_interior_1_int_warehouse_s_dlc_milo_"),
        new IplRegion("Sum2Basement", 810.0f, -3001.0f, -66.0f, 70.0f, true, true,
            "reh_int_placement_sum2", "reh_int_placement_sum2_interior_0_dlc_int_03_sum2_milo_",
            "reh_int_placement_sum2_interior_1_dlc_int_04_sum2_milo_"),
        new IplRegion("CounterfeitM23_2", 932.9f, -2269.6f, -49.0f, 65.0f, true, true,
            "m23_2_int_placement_m23_2", "m23_2_int_placement_m23_2_interior_1_int_counterfeit_milo_"),
        new IplRegion("ModShopM24_1", 655.0f, -2689.0f, -48.0f, 65.0f, true, true,
            "m24_1_int_placement_m24_1_g9ec", "m24_1_int_placement_m24_1_g9ec_interior_0_dlc_int_mod_milo_"),
        new IplRegion("ArenaVip", 2800.0f, -3932.0f, 184.0f, 95.0f, false, true,
            "xs_arena_interior", "xs_arena_interior_vip"),
        // OpenWorldInteriors surface/story custom IPL locations
        new IplRegion("UnionDepository", -5.0f, -692.0f, 15.1f, 45.0f, false, false,
            "FINBANK"),
        new IplRegion("FibLobby", 120.0f, -756.0f, 45.0f, 45.0f, false, false,
            "fiblobby"),
        new IplRegion("PillboxHospital", 305.0f, -588.0f, 43.3f, 55.0f, false, false,
            "rc12b_hospitalinterior"),
        new IplRegion("BahamaMamas", -1388.0f, -595.0f, 30.0f, 45.0f, false, true,
            "hei_sm_16_interior_v_bahama_milo_", "sm_16_interior_v_bahama_milo_"),
        new IplRegion("Tequilala", -563.0f, 282.0f, 82.0f, 45.0f, false, true,
            "hei_ss1_11_interior_v_rockclub_milo_", "ss1_11_interior_v_rockclub_milo_")
    };

    private bool _hasLastPos;
    private Vector3 _lastPos;
    private bool _hasSafePos;
    private Vector3 _lastSafePos;
    private int _lastInteriorId;
    private int _lastRegionIndex = -1;
    private int _stabilizePedsUntilMs;
    private int _lastCollisionPingMs;
    private readonly List<PinnedEntry> _pinnedHistory = new List<PinnedEntry>();
    private readonly Dictionary<int, int> _frozenPedDeadlines = new Dictionary<int, int>();
    private readonly string _logPath;

    public InteriorStabilityFix()
    {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string candidateScripts = Path.Combine(baseDir, "scripts");
        if (Directory.Exists(candidateScripts))
        {
            _logPath = Path.Combine(candidateScripts, "InteriorStabilityFix.log");
        }
        else
        {
            string cwdScripts = Path.Combine(Directory.GetCurrentDirectory(), "scripts");
            _logPath = Directory.Exists(cwdScripts)
                ? Path.Combine(cwdScripts, "InteriorStabilityFix.log")
                : Path.Combine(baseDir, "InteriorStabilityFix.log");
        }

        Tick += OnTick;
        Aborted += OnAborted;
        Interval = 0;
        Log("Initialized InteriorStabilityFix v2 (Metro + Multi-MLO Portal & Void Guard)");
    }

    private void OnTick(object sender, EventArgs e)
    {
        Ped player = (Game.Player != null) ? Game.Player.Character : null;
        if (player == null || !player.Exists())
        {
            return;
        }

        if (Game.IsPaused || Function.Call<bool>(Hash.GET_IS_LOADING_SCREEN_ACTIVE))
        {
            return;
        }

        GuardInteriorTransition(player);
    }

    private void GuardInteriorTransition(Ped player)
    {
        int now = Game.GameTime;
        Vector3 pos = player.Position;
        bool inVehicle = player.IsInVehicle();
        int interiorId = ResolveInteriorId(player, pos);
        bool jumped = _hasLastPos && !inVehicle && !player.IsDead && pos.DistanceTo(_lastPos) > TeleportDetectDist;

        // Snapshot safe ground BEFORE processing a jump/void so rescue returns outside the doorway,
        // including when the player drove up to a door before walking into it.
        Vector3 preStepPos = _hasLastPos ? _lastPos : pos;
        if (!jumped && !player.IsDead && !player.IsFalling && !player.IsRagdoll)
        {
            UpdateSafePosition(player, pos, interiorId);
        }

        int regionIdx = FindCustomRegion(pos);
        bool enteredCustomRegion = regionIdx != -1 && regionIdx != _lastRegionIndex;
        bool enteredNewInterior = interiorId != 0 && interiorId != _lastInteriorId;

        if (enteredCustomRegion)
        {
            EnsureRegionIpls(regionIdx);
            interiorId = ResolveInteriorId(player, pos);
        }

        if (jumped || enteredCustomRegion)
        {
            StabilizeTeleportOrCustomRegion(player, pos, preStepPos, interiorId, jumped, regionIdx);
            pos = player.Position;
            interiorId = ResolveInteriorId(player, pos);
            _stabilizePedsUntilMs = now + PedStabilizeWindowMs;
        }
        else if (enteredNewInterior)
        {
            // Normal walking/riding into an interior (including Metro tunnel & station chains):
            // NEVER call REFRESH_INTERIOR on already-ready portals/MLOs (that blanks the world into void).
            KeepCollisionWarm(player, pos, interiorId, onlyIfUnready: true);
            if (regionIdx != -1)
            {
                _stabilizePedsUntilMs = now + 2500;
            }
        }
        else if (interiorId != 0 || pos.Z < 24.0f)
        {
            // Keep Metro tunnels and active interiors warmed without refreshing or forcing unready transitions
            if (now - _lastCollisionPingMs >= 250)
            {
                _lastCollisionPingMs = now;
                KeepCollisionWarm(player, pos, interiorId, onlyIfUnready: true);
            }
        }

        PruneDistantPins(pos, interiorId, now);

        if (now < _stabilizePedsUntilMs || interiorId != 0)
        {
            GuardNearbyInteriorPeds(player, pos, now);
        }
        else if (_frozenPedDeadlines.Count > 0)
        {
            ReleaseExpiredFrozenPeds(now, forceAll: true);
        }

        // Void rescue net (catches deep void, unloaded underground shells, and sky shells, on foot or in vehicle)
        if (!Game.IsCutsceneActive && !player.IsDead && _hasSafePos && ShouldRescueFromVoid(player, pos, interiorId))
        {
            RescueEntityToSafePos(player, pos, "runtime void guard");
            pos = player.Position;
            interiorId = ResolveInteriorId(player, pos);
        }

        _lastPos = pos;
        _hasLastPos = true;
        _lastInteriorId = interiorId;
        _lastRegionIndex = regionIdx;
    }

    private int ResolveInteriorId(Ped player, Vector3 pos)
    {
        int id = Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, player);
        if (id == 0)
        {
            id = Function.Call<int>(Hash.GET_INTERIOR_AT_COORDS, pos.X, pos.Y, pos.Z);
        }
        return id;
    }

    private int FindCustomRegion(Vector3 pos)
    {
        for (int i = 0; i < CustomRegions.Length; i++)
        {
            IplRegion r = CustomRegions[i];
            if (r.UndergroundOnly && pos.Z > -5.0f)
            {
                continue;
            }
            if (Math.Abs(pos.Z - r.Center.Z) > 22.0f)
            {
                continue;
            }
            if (pos.DistanceTo(r.Center) <= r.Radius)
            {
                return i;
            }
        }
        return -1;
    }

    private void EnsureRegionIpls(int regionIdx)
    {
        if (regionIdx < 0 || regionIdx >= CustomRegions.Length)
        {
            return;
        }
        IplRegion region = CustomRegions[regionIdx];
        foreach (string ipl in region.Ipls)
        {
            if (!Function.Call<bool>(Hash.IS_IPL_ACTIVE, ipl))
            {
                Function.Call(Hash.REQUEST_IPL, ipl);
                Log(string.Format("Requested IPL '{0}' for region {1}", ipl, region.Name));
            }
        }
    }

    private void KeepCollisionWarm(Ped player, Vector3 pos, int interiorId, bool onlyIfUnready)
    {
        Function.Call(Hash.SET_ENTITY_LOAD_COLLISION_FLAG, player, true);
        Function.Call(Hash.REQUEST_COLLISION_AT_COORD, pos.X, pos.Y, pos.Z);

        if (interiorId != 0 && Function.Call<bool>(Hash.IS_VALID_INTERIOR, interiorId))
        {
            bool isReady = Function.Call<bool>(Hash.IS_INTERIOR_READY, interiorId);
            if (!onlyIfUnready || !isReady)
            {
                PinInteriorSafely(interiorId, pos);
            }
        }
    }

    private void PinInteriorSafely(int interiorId, Vector3 origin)
    {
        if (interiorId == 0)
        {
            return;
        }

        int now = Game.GameTime;
        for (int i = 0; i < _pinnedHistory.Count; i++)
        {
            if (_pinnedHistory[i].InteriorId == interiorId)
            {
                PinnedEntry updated = _pinnedHistory[i];
                updated.Origin = origin;
                updated.PinnedAtMs = now;
                _pinnedHistory[i] = updated;
                return;
            }
        }

        Function.Call(Hash.PIN_INTERIOR_IN_MEMORY, interiorId);
        _pinnedHistory.Add(new PinnedEntry
        {
            InteriorId = interiorId,
            Origin = origin,
            PinnedAtMs = now
        });
    }

    private void PruneDistantPins(Vector3 pos, int activeInteriorId, int now)
    {
        for (int i = _pinnedHistory.Count - 1; i >= 0; i--)
        {
            PinnedEntry entry = _pinnedHistory[i];
            if (entry.InteriorId == activeInteriorId)
            {
                continue;
            }

            bool tooMany = _pinnedHistory.Count > MaxTrackedPins;
            bool farAndOld = (now - entry.PinnedAtMs) >= PinKeepMinMs && pos.DistanceTo(entry.Origin) >= PinUnpinDist;
            if (farAndOld || (tooMany && i == 0 && (now - entry.PinnedAtMs) >= 1500))
            {
                try { Function.Call(Hash.UNPIN_INTERIOR, entry.InteriorId); } catch { }
                _pinnedHistory.RemoveAt(i);
            }
        }
    }

    private void StabilizeTeleportOrCustomRegion(Ped player, Vector3 pos, Vector3 preJumpPos, int interiorId, bool jumped, int regionIdx)
    {
        if (regionIdx != -1)
        {
            EnsureRegionIpls(regionIdx);
            interiorId = ResolveInteriorId(player, pos);

            if (interiorId != 0 && CustomRegions[regionIdx].EnsureUnlocked)
            {
                if (Function.Call<bool>(Hash.IS_INTERIOR_DISABLED, interiorId))
                {
                    Function.Call(Hash.DISABLE_INTERIOR, interiorId, false);
                }
                if (Function.Call<bool>(Hash.IS_INTERIOR_CAPPED, interiorId))
                {
                    Function.Call(Hash.CAP_INTERIOR, interiorId, false);
                }
            }
        }

        Function.Call(Hash.SET_ENTITY_LOAD_COLLISION_FLAG, player, true);
        Function.Call(Hash.REQUEST_COLLISION_AT_COORD, pos.X, pos.Y, pos.Z);

        if (interiorId != 0 && Function.Call<bool>(Hash.IS_VALID_INTERIOR, interiorId))
        {
            if (Function.Call<bool>(Hash.IS_INTERIOR_DISABLED, interiorId))
            {
                Function.Call(Hash.DISABLE_INTERIOR, interiorId, false);
            }
            if (Function.Call<bool>(Hash.IS_INTERIOR_CAPPED, interiorId))
            {
                Function.Call(Hash.CAP_INTERIOR, interiorId, false);
            }
            if (!Function.Call<bool>(Hash.IS_INTERIOR_READY, interiorId))
            {
                PinInteriorSafely(interiorId, pos);
                Function.Call(Hash.SET_INTERIOR_ACTIVE, interiorId, true);
                Function.Call(Hash.REFRESH_INTERIOR, interiorId);
            }
        }

        if (!jumped)
        {
            return;
        }

        // Preserve a valid pre-teleport safe fallback right outside the door if we came from solid ground
        float preGround;
        if (preJumpPos.Z > -50.0f && HasSolidFloor(preJumpPos, out preGround, 4.5f))
        {
            _lastSafePos = preJumpPos;
            _hasSafePos = true;
        }

        float groundZ;
        bool hasGroundNow = HasSolidFloor(pos, out groundZ, 6.0f);
        bool intReadyNow = interiorId == 0 || Function.Call<bool>(Hash.IS_INTERIOR_READY, interiorId);
        bool colLoadedNow = Function.Call<bool>(Hash.HAS_COLLISION_LOADED_AROUND_ENTITY, player);
        bool suspiciousShell = regionIdx != -1 || pos.Z < -15.0f || pos.Z > 150.0f;

        if (hasGroundNow && intReadyNow && colLoadedNow && !suspiciousShell)
        {
            return;
        }

        if (hasGroundNow && intReadyNow && interiorId != 0 && colLoadedNow)
        {
            return;
        }

        bool playerWasFrozen = player.IsPositionFrozen;
        var frozenPeds = new List<Ped>();
        bool startedLoadScene = false;
        try
        {
            if (!playerWasFrozen)
            {
                player.IsPositionFrozen = true;
            }
            foreach (Ped p in World.GetNearbyPeds(pos, 35.0f))
            {
                if (p != null && p.Exists() && p != player && !p.IsDead && !p.IsPositionFrozen)
                {
                    p.IsPositionFrozen = true;
                    frozenPeds.Add(p);
                }
            }

            startedLoadScene = Function.Call<bool>(Hash.NEW_LOAD_SCENE_START_SPHERE, pos.X, pos.Y, pos.Z, 45.0f, 0);

            int deadline = Game.GameTime + InteriorStreamTimeoutMs;
            while (Game.GameTime < deadline)
            {
                if (regionIdx != -1)
                {
                    EnsureRegionIpls(regionIdx);
                }
                Function.Call(Hash.REQUEST_COLLISION_AT_COORD, pos.X, pos.Y, pos.Z);

                if (interiorId == 0)
                {
                    interiorId = ResolveInteriorId(player, pos);
                    if (interiorId != 0 && Function.Call<bool>(Hash.IS_VALID_INTERIOR, interiorId))
                    {
                        PinInteriorSafely(interiorId, pos);
                        if (!Function.Call<bool>(Hash.IS_INTERIOR_READY, interiorId))
                        {
                            Function.Call(Hash.SET_INTERIOR_ACTIVE, interiorId, true);
                            Function.Call(Hash.REFRESH_INTERIOR, interiorId);
                        }
                    }
                }

                bool intReady = interiorId == 0 || Function.Call<bool>(Hash.IS_INTERIOR_READY, interiorId);
                float gNow;
                bool hasGround = HasSolidFloor(pos, out gNow, 6.0f);
                bool hasCol = Function.Call<bool>(Hash.HAS_COLLISION_LOADED_AROUND_ENTITY, player);
                if (intReady && hasGround && (hasCol || interiorId != 0))
                {
                    break;
                }
                Yield();
            }
        }
        finally
        {
            if (startedLoadScene)
            {
                try { Function.Call(Hash.NEW_LOAD_SCENE_STOP); } catch { }
            }

            float gFinal;
            bool finalHasGround = HasSolidFloor(pos, out gFinal, 6.0f);
            bool finalHasCol = Function.Call<bool>(Hash.HAS_COLLISION_LOADED_AROUND_ENTITY, player);
            int finalInt = ResolveInteriorId(player, pos);
            bool isVoidDestination = !finalHasGround && (pos.Z < -12.0f || pos.Z > 150.0f || (finalInt == 0 && !finalHasCol));

            if (isVoidDestination && _hasSafePos && !player.IsDead && !Game.IsCutsceneActive)
            {
                // Abort falling into an unloaded void interior by restoring outside before unfreezing
                RescueEntityToSafePos(player, pos, "aborted unloaded void interior");
                if (player.Exists() && !playerWasFrozen)
                {
                    player.IsPositionFrozen = false;
                }
                foreach (Ped p in frozenPeds)
                {
                    if (p != null && p.Exists())
                    {
                        p.IsPositionFrozen = false;
                    }
                }
                GTA.UI.Screen.ShowSubtitle("~y~Interior unavailable in Story Mode — returned safely outside.", 3500);
            }
            else
            {
                if (player.Exists() && !playerWasFrozen)
                {
                    player.IsPositionFrozen = false;
                }
                foreach (Ped p in frozenPeds)
                {
                    if (p != null && p.Exists())
                    {
                        float pGround;
                        if (HasSolidFloor(p.Position, out pGround, 6.0f) && p.Position.Z < pGround)
                        {
                            p.PositionNoOffset = new Vector3(p.Position.X, p.Position.Y, pGround + 0.05f);
                        }
                        p.IsPositionFrozen = false;
                    }
                }
                Log(string.Format("Stabilized teleport to {0} (interior={1}, ground={2}, frozen={3} peds)",
                    pos, finalInt, finalHasGround, frozenPeds.Count));
            }
        }
    }

    private void GuardNearbyInteriorPeds(Ped player, Vector3 centerPos, int now)
    {
        ReleaseExpiredFrozenPeds(now, forceAll: false);

        float centerGround;
        bool hasCenterGround = HasSolidFloor(centerPos, out centerGround, 5.0f);

        foreach (Ped p in World.GetNearbyPeds(centerPos, 35.0f))
        {
            if (p == null || !p.Exists() || p == player || p.IsDead || p.IsInVehicle())
            {
                continue;
            }

            Vector3 pp = p.Position;
            bool fallingHard = (p.IsFalling && p.Velocity.Z < -3.5f) || (hasCenterGround && pp.Z < centerPos.Z - 4.0f);
            if (!fallingHard && _frozenPedDeadlines.ContainsKey(p.Handle))
            {
                continue;
            }

            if (!fallingHard && now >= _stabilizePedsUntilMs)
            {
                continue;
            }

            float pgZ;
            bool hasPedGround = HasSolidFloor(pp, out pgZ, 4.5f);
            if (!hasPedGround)
            {
                Function.Call(Hash.REQUEST_COLLISION_AT_COORD, pp.X, pp.Y, pp.Z);
                if (!p.IsPositionFrozen && !_frozenPedDeadlines.ContainsKey(p.Handle))
                {
                    p.IsPositionFrozen = true;
                    _frozenPedDeadlines[p.Handle] = now + MaxPedFreezeMs;
                }
            }
            else if (pp.Z < pgZ - 0.5f)
            {
                p.PositionNoOffset = new Vector3(pp.X, pp.Y, pgZ + 0.05f);
                if (_frozenPedDeadlines.ContainsKey(p.Handle))
                {
                    p.IsPositionFrozen = false;
                    _frozenPedDeadlines.Remove(p.Handle);
                }
            }
        }
    }

    private void ReleaseExpiredFrozenPeds(int now, bool forceAll)
    {
        if (_frozenPedDeadlines.Count == 0)
        {
            return;
        }

        var toRemove = new List<int>();
        foreach (KeyValuePair<int, int> kv in _frozenPedDeadlines)
        {
            Entity ent = Entity.FromHandle(kv.Key);
            if (ent == null || !ent.Exists())
            {
                toRemove.Add(kv.Key);
                continue;
            }

            float gz;
            bool ready = HasSolidFloor(ent.Position, out gz, 4.5f);
            if (forceAll || ready || now >= kv.Value)
            {
                if (ready && ent.Position.Z < gz - 0.3f)
                {
                    ent.PositionNoOffset = new Vector3(ent.Position.X, ent.Position.Y, gz + 0.05f);
                }
                ent.IsPositionFrozen = false;
                toRemove.Add(kv.Key);
            }
        }

        foreach (int h in toRemove)
        {
            _frozenPedDeadlines.Remove(h);
        }
    }

    private void UpdateSafePosition(Ped player, Vector3 pos, int interiorId)
    {
        // Only treat high/underground positions as safe if collision + floor actually exist under player
        if (pos.Z < -90.0f)
        {
            return;
        }

        float groundZ;
        if (HasSolidFloor(pos, out groundZ, 4.0f))
        {
            // Avoid overwriting safe surface spot with a shaky unpinned sky shell unless interior is valid & ready
            if (pos.Z > 150.0f && (interiorId == 0 || !Function.Call<bool>(Hash.IS_INTERIOR_READY, interiorId)))
            {
                return;
            }
            _lastSafePos = pos;
            _hasSafePos = true;
        }
    }

    private bool HasSolidFloor(Vector3 pos, out float groundZ, float maxDelta)
    {
        if (World.GetGroundHeight(pos + new Vector3(0f, 0f, 1.5f), out groundZ, GetGroundHeightMode.Normal))
        {
            return Math.Abs(groundZ - pos.Z) <= maxDelta;
        }
        return false;
    }

    private bool ShouldRescueFromVoid(Ped player, Vector3 pos, int interiorId)
    {
        if (pos.Z < VoidZHardFloor)
        {
            return true;
        }

        if (pos.Z < UndergroundVoidZ && player.IsFalling && player.Velocity.Z < -6.0f)
        {
            float gz;
            if (!HasSolidFloor(pos, out gz, 8.0f))
            {
                return true;
            }
        }

        if (pos.Z > 120.0f && player.IsFalling && player.Velocity.Z < -18.0f)
        {
            float gz;
            if (!HasSolidFloor(pos, out gz, 12.0f))
            {
                return true;
            }
        }

        return false;
    }

    private void RescueEntityToSafePos(Ped player, Vector3 voidPos, string reason)
    {
        Function.Call(Hash.REQUEST_COLLISION_AT_COORD, _lastSafePos.X, _lastSafePos.Y, _lastSafePos.Z);
        Vehicle veh = player.IsInVehicle() ? player.CurrentVehicle : null;
        if (veh != null && veh.Exists())
        {
            veh.Velocity = Vector3.Zero;
            veh.PositionNoOffset = _lastSafePos;
        }
        else
        {
            player.Velocity = Vector3.Zero;
            player.PositionNoOffset = _lastSafePos;
        }
        Log(string.Format("Rescued player ({0}) from {1} -> restored {2}", reason, voidPos, _lastSafePos));
    }

    private void OnAborted(object sender, EventArgs e)
    {
        foreach (PinnedEntry entry in _pinnedHistory)
        {
            try { Function.Call(Hash.UNPIN_INTERIOR, entry.InteriorId); } catch { }
        }
        _pinnedHistory.Clear();
        ReleaseExpiredFrozenPeds(int.MaxValue, forceAll: true);
    }

    private void Log(string msg)
    {
        try
        {
            File.AppendAllText(_logPath, string.Format("{0:HH:mm:ss} {1}{2}", DateTime.Now, msg, Environment.NewLine));
        }
        catch
        {
        }
    }
}
