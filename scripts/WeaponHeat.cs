using System;
using System.Collections.Generic;
using GTA;
using GTA.Math;
using GTA.Native;

// WeaponHeat - barrels, muzzle tips and silencers glow red hot under sustained fire
// for both the player and nearby bodyguards/NPCs.
public class WeaponHeat : Script
{
    private bool enabled = true;
    private bool applyToNpcs = true;
    private float npcRange = 75f;
    private float heatUpSeconds = 1.8f;
    private float coolDownSeconds = 6.5f;
    private float lightRange = 1.35f;
    private float lightIntensity = 6.0f;
    private float glowThreshold = 0.08f;
    private float muzzleForwardOffset = 0.34f;
    private float suppressorForwardOffset = 0.50f;
    private float suppressorLightRange = 1.85f;
    private float suppressorLightIntensity = 7.5f;
    private bool smokeEnabled = true;
    private int smokeIntervalMs = 260;

    private readonly Dictionary<long, float> heatByPedWeapon = new Dictionary<long, float>();
    private readonly Dictionary<long, int> pedWeaponMeta = new Dictionary<long, int>();
    private readonly List<WeaponComponentHash> suppressors = new List<WeaponComponentHash>();
    private readonly List<long> toRemove = new List<long>();
    private readonly List<long> activeKeys = new List<long>();
    private readonly Random rng = new Random();
    private int lastTickTime;
    private int lastSmokeTime = int.MinValue / 2;

    public WeaponHeat()
    {
        LoadSettings();
        BuildSuppressorList();
        Tick += OnTick;
        Interval = 0;
        lastTickTime = Game.GameTime;
    }

    private void LoadSettings()
    {
        try
        {
            ScriptSettings settings = ScriptSettings.Load(@"scripts\WeaponHeat.ini");

            enabled = settings.GetValue("WeaponHeat", "Enabled", enabled);
            applyToNpcs = settings.GetValue("WeaponHeat", "ApplyToNpcs", applyToNpcs);
            npcRange = settings.GetValue("WeaponHeat", "NpcRange", npcRange);
            heatUpSeconds = settings.GetValue("WeaponHeat", "HeatUpSeconds", heatUpSeconds);
            coolDownSeconds = settings.GetValue("WeaponHeat", "CoolDownSeconds", coolDownSeconds);
            lightRange = settings.GetValue("WeaponHeat", "LightRange", lightRange);
            lightIntensity = settings.GetValue("WeaponHeat", "LightIntensity", lightIntensity);
            glowThreshold = settings.GetValue("WeaponHeat", "GlowThreshold", glowThreshold);
            muzzleForwardOffset = settings.GetValue("WeaponHeat", "MuzzleForwardOffset", muzzleForwardOffset);
            suppressorForwardOffset = settings.GetValue("WeaponHeat", "SuppressorForwardOffset", suppressorForwardOffset);
            suppressorLightRange = settings.GetValue("WeaponHeat", "SuppressorLightRange", suppressorLightRange);
            suppressorLightIntensity = settings.GetValue("WeaponHeat", "SuppressorLightIntensity", suppressorLightIntensity);
            smokeEnabled = settings.GetValue("WeaponHeat", "SmokeEnabled", smokeEnabled);
            smokeIntervalMs = settings.GetValue("WeaponHeat", "SmokeIntervalMs", smokeIntervalMs);

            if (heatUpSeconds < 0.1f) heatUpSeconds = 0.1f;
            if (coolDownSeconds < 0.1f) coolDownSeconds = 0.1f;
            if (glowThreshold < 0.01f) glowThreshold = 0.01f;
            if (glowThreshold > 0.9f) glowThreshold = 0.9f;
            if (smokeIntervalMs < 50) smokeIntervalMs = 50;
            if (lightRange < 0.1f) lightRange = 0.1f;
            if (lightIntensity < 0.1f) lightIntensity = 0.1f;
            if (suppressorForwardOffset < 0.05f) suppressorForwardOffset = 0.05f;
            if (suppressorLightRange < 0.1f) suppressorLightRange = 0.1f;
            if (suppressorLightIntensity < 0.1f) suppressorLightIntensity = 0.1f;
            if (npcRange < 10f) npcRange = 10f;
        }
        catch
        {
            // Keep defaults if ini is missing or malformed.
        }
    }

    private void BuildSuppressorList()
    {
        suppressors.Clear();
        WeaponComponentHash[] all = WeaponComponent.GetAllHashes();
        foreach (WeaponComponentHash hash in all)
        {
            if (hash.ToString().ToLowerInvariant().Contains("supp"))
            {
                suppressors.Add(hash);
            }
        }
    }

    private bool HasSuppressor(Ped ped, WeaponHash weaponHash)
    {
        if (weaponHash == WeaponHash.Unarmed || suppressors.Count == 0) return false;
        foreach (WeaponComponentHash supp in suppressors)
        {
            if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON_COMPONENT, ped, weaponHash, supp)) return true;
        }
        return false;
    }

    private static long MakeKey(int pedHandle, int weaponHash)
    {
        return (((long)pedHandle) << 32) | (uint)weaponHash;
    }

    private void OnTick(object sender, EventArgs e)
    {
        int now = Game.GameTime;
        float dt = (now - lastTickTime) / 1000.0f;
        lastTickTime = now;
        if (dt <= 0f || dt > 0.5f) dt = 0.016f;

        Ped player = Game.Player.Character;
        if (player == null || !player.Exists())
        {
            heatByPedWeapon.Clear();
            pedWeaponMeta.Clear();
            return;
        }

        if (!enabled || Game.IsPaused || player.IsDead) return;

        // 1. Register shooting heat for player and nearby shooting peds
        ProcessShooter(player, dt);
        if (applyToNpcs)
        {
            Ped[] nearby = World.GetNearbyPeds(player.Position, npcRange);
            for (int i = 0; i < nearby.Length; i++)
            {
                Ped p = nearby[i];
                if (p == null || !p.Exists() || p.Handle == player.Handle || p.IsDead || !p.IsHuman) continue;
                if (p.IsShooting)
                {
                    ProcessShooter(p, dt);
                }
            }
        }

        // 2. Cool down all tracked weapons and draw glow
        float coolStep = (1.0f / coolDownSeconds) * dt;
        float heatStep = (1.0f / heatUpSeconds) * dt;

        activeKeys.Clear();
        foreach (long k in heatByPedWeapon.Keys) activeKeys.Add(k);

        toRemove.Clear();
        for (int i = 0; i < activeKeys.Count; i++)
        {
            long key = activeKeys[i];
            int pedHandle = (int)(key >> 32);
            int wHash = pedWeaponMeta[key];
            Ped ped = Entity.FromHandle(pedHandle) as Ped;

            if (ped == null || !ped.Exists() || ped.IsDead)
            {
                toRemove.Add(key);
                continue;
            }

            WeaponHash currentWeapon = ped.Weapons.Current.Hash;
            int currentInt = unchecked((int)currentWeapon);
            bool holdingThis = (currentInt == wHash);
            bool shootingThis = holdingThis && ped.IsShooting;

            float heat = heatByPedWeapon[key];
            if (!shootingThis)
            {
                heat -= coolStep;
            }
            else
            {
                // Already incremented in ProcessShooter; clamp cleanly
                if (heat > 1f) heat = 1f;
            }

            if (heat <= 0f)
            {
                toRemove.Add(key);
                continue;
            }

            heatByPedWeapon[key] = heat;

            if (holdingThis && heat > glowThreshold)
            {
                DrawGlow(ped, currentWeapon, heat, now);
            }
        }

        for (int i = 0; i < toRemove.Count; i++)
        {
            heatByPedWeapon.Remove(toRemove[i]);
            pedWeaponMeta.Remove(toRemove[i]);
        }

        // Keep dictionary bounded
        if (heatByPedWeapon.Count > 48)
        {
            heatByPedWeapon.Clear();
            pedWeaponMeta.Clear();
        }
    }

    private void ProcessShooter(Ped ped, float dt)
    {
        WeaponHash currentWeapon = ped.Weapons.Current.Hash;
        int wHash = unchecked((int)currentWeapon);
        if (wHash == 0 || currentWeapon == WeaponHash.Unarmed) return;
        if (!ped.IsShooting) return;

        long key = MakeKey(ped.Handle, wHash);
        float current;
        if (!heatByPedWeapon.TryGetValue(key, out current))
        {
            current = 0f;
            pedWeaponMeta[key] = wHash;
        }
        current += (1.0f / heatUpSeconds) * dt;
        if (current > 1f) current = 1f;
        heatByPedWeapon[key] = current;
    }

    private void DrawGlow(Ped ped, WeaponHash weaponHash, float heat, int now)
    {
        Vector3 muzzle;
        bool suppressed;
        if (!TryGetMuzzle(ped, weaponHash, out muzzle, out suppressed)) return;

        float t = (heat - glowThreshold) / (1f - glowThreshold);
        if (t < 0f) t = 0f;
        if (t > 1f) t = 1f;

        float flicker = 0.86f + (float)rng.NextDouble() * 0.14f;
        int r = (int)Math.Min(255f, 125f + 130f * t);
        int g = (int)Math.Min(255f, 22f + 135f * t * t);
        int b = (int)Math.Min(255f, 8f + 42f * t * t * t);

        float range = (suppressed ? suppressorLightRange : lightRange) * (0.65f + 0.6f * t);
        float intensity = (suppressed ? suppressorLightIntensity : lightIntensity) * t * flicker;

        Function.Call(Hash.DRAW_LIGHT_WITH_RANGE,
            muzzle.X, muzzle.Y, muzzle.Z, r, g, b, range, intensity);

        Function.Call(Hash.DRAW_LIGHT_WITH_RANGE,
            muzzle.X, muzzle.Y, muzzle.Z,
            Math.Min(255, r + 50), Math.Min(255, g + 60), Math.Min(255, b + 30),
            range * 0.45f, intensity * 0.85f);

        if (smokeEnabled && heat > 0.5f && now - lastSmokeTime > smokeIntervalMs && rng.NextDouble() < 0.45)
        {
            lastSmokeTime = now;
            Function.Call(Hash.START_PARTICLE_FX_NON_LOOPED_AT_COORD,
                "muz_silencer_smoke",
                muzzle.X, muzzle.Y, muzzle.Z,
                0f, 0f, 0f, 0.45f,
                false, false, false);
        }
    }

    private bool TryGetMuzzle(Ped ped, WeaponHash weaponHash, out Vector3 muzzle, out bool suppressed)
    {
        muzzle = Vector3.Zero;
        suppressed = HasSuppressor(ped, weaponHash);

        if (muzzleForwardOffset < 0.05f) muzzleForwardOffset = 0.05f;
        if (suppressorForwardOffset < 0.05f) suppressorForwardOffset = 0.05f;

        float forwardOffset = suppressed ? suppressorForwardOffset : muzzleForwardOffset;

        int handle = Function.Call<int>(Hash.GET_CURRENT_PED_WEAPON_ENTITY_INDEX, ped, false);
        if (handle != 0)
        {
            Vector3 pos = Function.Call<Vector3>(Hash.GET_ENTITY_COORDS, handle, true);
            Vector3 fwd = Function.Call<Vector3>(Hash.GET_ENTITY_FORWARD_VECTOR, handle);
            muzzle = pos + fwd * forwardOffset;
            return true;
        }

        muzzle = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS,
            ped, 0.11f, 0.40f, 0.17f);
        return true;
    }
}
