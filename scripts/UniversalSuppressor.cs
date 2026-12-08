using System;
using System.Collections.Generic;
using GTA;
using GTA.Native;

// UniversalSuppressor - automatically fits compatible suppressors onto the player's guns
// AND nearby bodyguards/NPCs so everyone can run quiet with glowing cans.
public class UniversalSuppressor : Script
{
    private bool enabled = true;
    private bool allCarriedWeapons = true;
    private bool applyToNpcs = true;
    private float npcRange = 85f;
    private int maxNpcsPerPass = 24;
    private int recheckMs = 1200;
    private int switchDelayMs = 250;
    private bool notifyOnFit = false;

    private readonly List<WeaponComponentHash> suppressors = new List<WeaponComponentHash>();
    private readonly HashSet<WeaponHash> fitted = new HashSet<WeaponHash>();

    private WeaponHash lastWeapon = WeaponHash.Unarmed;
    private int switchedAt;
    private int lastPassTime;

    public UniversalSuppressor()
    {
        LoadSettings();
        BuildSuppressorList();
        Tick += OnTick;
        Interval = 0;
        switchedAt = Game.GameTime;
        lastPassTime = int.MinValue / 2;
    }

    private void LoadSettings()
    {
        try
        {
            ScriptSettings settings = ScriptSettings.Load(@"scripts\UniversalSuppressor.ini");
            enabled = settings.GetValue("UniversalSuppressor", "Enabled", enabled);
            allCarriedWeapons = settings.GetValue("UniversalSuppressor", "AllCarriedWeapons", allCarriedWeapons);
            applyToNpcs = settings.GetValue("UniversalSuppressor", "ApplyToNpcs", applyToNpcs);
            npcRange = settings.GetValue("UniversalSuppressor", "NpcRange", npcRange);
            maxNpcsPerPass = settings.GetValue("UniversalSuppressor", "MaxNpcsPerPass", maxNpcsPerPass);
            recheckMs = settings.GetValue("UniversalSuppressor", "RecheckMs", recheckMs);
            switchDelayMs = settings.GetValue("UniversalSuppressor", "SwitchDelayMs", switchDelayMs);
            notifyOnFit = settings.GetValue("UniversalSuppressor", "NotifyOnFit", notifyOnFit);

            if (recheckMs < 250) recheckMs = 250;
            if (switchDelayMs < 0) switchDelayMs = 0;
            if (npcRange < 10f) npcRange = 10f;
            if (maxNpcsPerPass < 1) maxNpcsPerPass = 1;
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

    private void OnTick(object sender, EventArgs e)
    {
        if (!enabled) return;

        Ped player = Game.Player.Character;
        if (player == null || !player.Exists() || player.IsDead || Game.IsPaused) return;

        int now = Game.GameTime;
        WeaponHash current = player.Weapons.Current.Hash;
        if (current != lastWeapon)
        {
            lastWeapon = current;
            switchedAt = now;
        }

        if (now - switchedAt < switchDelayMs) return;
        if (now - lastPassTime < recheckMs) return;
        lastPassTime = now;

        Apply(player, allCarriedWeapons, true);

        if (applyToNpcs)
        {
            Ped[] nearby = World.GetNearbyPeds(player.Position, npcRange);
            int processed = 0;
            for (int i = 0; i < nearby.Length && processed < maxNpcsPerPass; i++)
            {
                Ped p = nearby[i];
                if (p == null || !p.Exists() || p.Handle == player.Handle || p.IsDead || !p.IsHuman) continue;
                WeaponHash w = p.Weapons.Current.Hash;
                if (w == WeaponHash.Unarmed || unchecked((int)w) == 0) continue;
                Fit(p, w, false);
                processed++;
            }
        }
    }

    private void Apply(Ped ped, bool allCarried, bool allowNotify)
    {
        if (allCarried)
        {
            List<WeaponHash> carried = new List<WeaponHash>();
            foreach (Weapon weapon in ped.Weapons)
            {
                carried.Add(weapon.Hash);
            }
            foreach (WeaponHash hash in carried)
            {
                Fit(ped, hash, allowNotify);
            }
        }

        Fit(ped, ped.Weapons.Current.Hash, allowNotify);
    }

    private void Fit(Ped ped, WeaponHash weaponHash, bool allowNotify)
    {
        if (weaponHash == WeaponHash.Unarmed) return;
        if (unchecked((int)weaponHash) == 0) return;

        foreach (WeaponComponentHash supp in suppressors)
        {
            if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON_COMPONENT, ped, weaponHash, supp))
            {
                return;
            }
        }

        foreach (WeaponComponentHash supp in suppressors)
        {
            if (!Function.Call<bool>(Hash.DOES_WEAPON_TAKE_WEAPON_COMPONENT, weaponHash, supp)) continue;

            Function.Call(Hash.GIVE_WEAPON_COMPONENT_TO_PED, ped, weaponHash, supp);

            if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON_COMPONENT, ped, weaponHash, supp))
            {
                if (allowNotify && notifyOnFit && fitted.Add(weaponHash))
                {
                    Function.Call(Hash.BEGIN_TEXT_COMMAND_THEFEED_POST, "STRING");
                    Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, "~g~Suppressor fitted:~s~ " + Weapon.GetDisplayNameFromHash(weaponHash));
                    Function.Call(Hash.END_TEXT_COMMAND_THEFEED_POST_TICKER, false, false);
                }
                return;
            }
        }
    }
}
