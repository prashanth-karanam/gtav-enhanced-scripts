using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;

/// <summary>
/// Keeps Story Mode character mission icons (M, L, T, F, B, C, H, S, ?), heist/dealer
/// icons, and active objective dots (sprite 1) visible on ViMinimap and the Pause Map:
/// - Upgrades Display=3 (Main Map Only) mission blips to Display=2 (Radar + Map) every tick
/// - Keeps Story/Character mission letter blips long-range so ViMinimap pins them on the rim
/// - Logs live blip census (sprites 0..1000) to scripts\MissionBlipFix.log on startup & F6
/// </summary>
public class MissionBlipFix : Script
{
    private static readonly int[] MissionLetterSprites = new[]
    {
        66,  // ? (Strangers & Freaks)
        76,  // A
        77,  // L (Lester)
        78,  // M (Michael)
        79,  // T (Trevor)
        80,  // H (Heist)
        84,  // Skull / Bounty
        86,  // F (Franklin)
        88,  // F (Franklin)
        89,  // C
        96,  // H (Heist)
        104, // H
        105, // H
        106, // B (Barry / Bureau)
        107, // H
        108, // $
        112, // X
        113, // H
        118, // H
        119, // Crosshair / Target
        120, // S (Solomon)
        206, // F
        207, // $
        208, // T
        209, // T
        210  // F
    };

    private static readonly int[] ActivitySprites = new[]
    {
        140, // Dealer
        374, // Stash the bag
        500, // Banks
        616, // Van shipment
        617, // Jeweller
        618, // Stalled boat
        677  // Port containers
    };

    private readonly string _logPath;
    private bool _f6WasDown;
    private bool _initialLogged;
    private int _initAtMs;
    private string _lastWho = "";

    public MissionBlipFix()
    {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string candidate = Path.Combine(baseDir, "scripts");
        _logPath = Directory.Exists(candidate)
            ? Path.Combine(candidate, "MissionBlipFix.log")
            : Path.Combine(baseDir, "MissionBlipFix.log");

        _initAtMs = Game.GameTime + 3000;
        Tick += OnTick;
        Interval = 0;
    }

    private static string SpriteLabel(int s)
    {
        switch (s)
        {
            case 66: return "?";
            case 76: return "A";
            case 77: return "L";
            case 78: return "M";
            case 79: case 208: case 209: return "T";
            case 80: case 96: case 104: case 105: case 107: case 113: case 118: return "H";
            case 86: case 88: case 206: case 210: return "F";
            case 89: return "C";
            case 106: return "B";
            case 112: return "X";
            case 120: return "S";
            case 140: return "Dealer";
            case 374: return "Stash";
            case 500: return "Bank";
            case 616: return "Van";
            case 617: return "Jewel";
            case 618: return "Boat";
            case 677: return "Port";
            default: return "#" + s;
        }
    }

    private string GetActiveCharacterName()
    {
        Ped player = Game.Player.Character;
        if (player == null || !player.Exists()) return "Unknown";
        int h = player.Model.Hash;
        if (h == unchecked((int)PedHash.Michael)) return "Michael";
        if (h == unchecked((int)PedHash.Franklin)) return "Franklin";
        if (h == unchecked((int)PedHash.Trevor)) return "Trevor";
        return "Custom(0x" + h.ToString("X8") + ")";
    }

    private static readonly int[] RimClutterSprites = new[]
    {
        350, // SafehousesReloaded
        357, // SafehousesReloaded / Garage
        417, // JobCenterV
        524, // AutoDealers
        683, // Custom buildings
        827, // Custom buildings
        956  // Custom buildings
    };

    private int _lastDeclutterMs;

    private void EnforceMissionBlipsEveryTick()
    {
        foreach (int sprite in MissionLetterSprites)
        {
            int blip = Function.Call<int>(Hash.GET_FIRST_BLIP_INFO_ID, sprite);
            int guard = 0;
            while (Function.Call<bool>(Hash.DOES_BLIP_EXIST, blip) && guard < 32)
            {
                guard++;
                int disp = Function.Call<int>(Hash.GET_BLIP_INFO_ID_DISPLAY, blip);
                if (disp != 2)
                {
                    Function.Call(Hash.SET_BLIP_DISPLAY, blip, 2);
                }
                if (Function.Call<bool>(Hash.IS_BLIP_SHORT_RANGE, blip))
                {
                    Function.Call(Hash.SET_BLIP_AS_SHORT_RANGE, blip, false);
                }
                int alpha = Function.Call<int>(Hash.GET_BLIP_ALPHA, blip);
                if (alpha < 255)
                {
                    Function.Call(Hash.SET_BLIP_ALPHA, blip, 255);
                }
                Function.Call(Hash.SET_BLIP_PRIORITY, blip, 9);
                blip = Function.Call<int>(Hash.GET_NEXT_BLIP_INFO_ID, sprite);
            }
        }

        int dotBlip = Function.Call<int>(Hash.GET_FIRST_BLIP_INFO_ID, 1);
        int dotGuard = 0;
        while (Function.Call<bool>(Hash.DOES_BLIP_EXIST, dotBlip) && dotGuard < 64)
        {
            dotGuard++;
            bool hasRoute = Function.Call<bool>(Hash.DOES_BLIP_HAVE_GPS_ROUTE, dotBlip);
            if (hasRoute)
            {
                int disp = Function.Call<int>(Hash.GET_BLIP_INFO_ID_DISPLAY, dotBlip);
                if (disp != 2)
                {
                    Function.Call(Hash.SET_BLIP_DISPLAY, dotBlip, 2);
                }
                Function.Call(Hash.SET_BLIP_AS_SHORT_RANGE, dotBlip, false);
                Function.Call(Hash.SET_BLIP_ALPHA, dotBlip, 255);
            }
            dotBlip = Function.Call<int>(Hash.GET_NEXT_BLIP_INFO_ID, 1);
        }

        int now = Game.GameTime;
        if (now - _lastDeclutterMs >= 500)
        {
            _lastDeclutterMs = now;
            // Reveal the entire map (remove fog of war)
            Function.Call(Hash.SET_MINIMAP_HIDE_FOW, true);
            foreach (int sprite in RimClutterSprites)
            {
                int blip = Function.Call<int>(Hash.GET_FIRST_BLIP_INFO_ID, sprite);
                int guard = 0;
                while (Function.Call<bool>(Hash.DOES_BLIP_EXIST, blip) && guard < 120)
                {
                    guard++;
                    if (!Function.Call<bool>(Hash.IS_BLIP_SHORT_RANGE, blip))
                    {
                        Function.Call(Hash.SET_BLIP_AS_SHORT_RANGE, blip, true);
                    }
                    blip = Function.Call<int>(Hash.GET_NEXT_BLIP_INFO_ID, sprite);
                }
            }
        }
    }

    private static readonly int[] ExtraInspectSprites = new[]
    {
        369, 407, 498, 515, 544, 683, 729, 826, 827, 956
    };

    private static readonly string[] CoreScriptNames = new[]
    {
        "main",
        "main_persistent",
        "blip_controller",
        "mission_triggerer_a",
        "mission_triggerer_b",
        "mission_triggerer_c",
        "mission_triggerer_d",
        "controller_ambientarea",
        "respawn_controller",
        "director_mode"
    };

    private static int GetStatInt(string statName)
    {
        try
        {
            OutputArgument outVal = new OutputArgument();
            Function.Call<bool>(Hash.STAT_GET_INT, Game.GenerateHash(statName), outVal, -1);
            return outVal.GetResult<int>();
        }
        catch
        {
            return -1;
        }
    }

    private int DeduplicateLeakedBlips()
    {
        int removed = 0;
        var seen = new List<Vector3>();
        int blip = Function.Call<int>(Hash.GET_FIRST_BLIP_INFO_ID, 524);
        var toDelete = new List<int>();
        int guard = 0;
        while (Function.Call<bool>(Hash.DOES_BLIP_EXIST, blip) && guard < 300)
        {
            guard++;
            Vector3 c = Function.Call<Vector3>(Hash.GET_BLIP_INFO_ID_COORD, blip);
            bool dup = false;
            for (int i = 0; i < seen.Count; i++)
            {
                float dx = seen[i].X - c.X;
                float dy = seen[i].Y - c.Y;
                if ((dx * dx + dy * dy) < 4.0f)
                {
                    dup = true;
                    break;
                }
            }
            if (dup)
            {
                toDelete.Add(blip);
            }
            else
            {
                seen.Add(c);
            }
            blip = Function.Call<int>(Hash.GET_NEXT_BLIP_INFO_ID, 524);
        }

        for (int i = 0; i < toDelete.Count; i++)
        {
            int b = toDelete[i];
            try
            {
                if (Function.Call<bool>(Hash.DOES_BLIP_EXIST, b))
                {
                    new Blip(b).Delete();
                    removed++;
                }
            }
            catch
            {
            }
        }
        return removed;
    }

    private void WriteBlipCensusAndNotify(bool showSubtitle)
    {
        int deduped = DeduplicateLeakedBlips();
        Ped player = Game.Player.Character;
        Vector3 pPos = (player != null && player.Exists()) ? player.Position : Vector3.Zero;
        string who = GetActiveCharacterName();

        int totalBlips = 0;
        int blipsBefore77 = 0;
        var spriteCounts = new List<string>();
        var missionDetails = new List<string>();
        var extraDetails = new List<string>();
        var foundCounts = new Dictionary<string, int>();

        var missionSet = new HashSet<int>(MissionLetterSprites);
        foreach (int s in ActivitySprites) missionSet.Add(s);
        var extraSet = new HashSet<int>(ExtraInspectSprites);

        for (int s = 0; s <= 1500; s++)
        {
            int blip = Function.Call<int>(Hash.GET_FIRST_BLIP_INFO_ID, s);
            int cnt = 0;
            while (Function.Call<bool>(Hash.DOES_BLIP_EXIST, blip) && cnt < 200)
            {
                cnt++;
                totalBlips++;
                if (s < 77) blipsBefore77++;

                if (missionSet.Contains(s))
                {
                    int disp = Function.Call<int>(Hash.GET_BLIP_INFO_ID_DISPLAY, blip);
                    int btype = Function.Call<int>(Hash.GET_BLIP_INFO_ID_TYPE, blip);
                    int alpha = Function.Call<int>(Hash.GET_BLIP_ALPHA, blip);
                    bool sr = Function.Call<bool>(Hash.IS_BLIP_SHORT_RANGE, blip);
                    int hudCol = Function.Call<int>(Hash.GET_BLIP_HUD_COLOUR, blip);
                    Vector3 c = Function.Call<Vector3>(Hash.GET_BLIP_INFO_ID_COORD, blip);
                    float dist = c.DistanceTo(pPos);
                    string lbl = SpriteLabel(s);
                    int cur;
                    foundCounts.TryGetValue(lbl, out cur);
                    foundCounts[lbl] = cur + 1;
                    missionDetails.Add(string.Format(
                        "  {0} (sprite={1}): disp={2}, type={3}, shortRange={4}, alpha={5}, hudCol={6}, dist={7:F0}m, pos=({8:F1},{9:F1},{10:F1})",
                        lbl, s, disp, btype, sr, alpha, hudCol, dist, c.X, c.Y, c.Z));
                }
                else if (extraSet.Contains(s) && cnt <= 2)
                {
                    Vector3 c = Function.Call<Vector3>(Hash.GET_BLIP_INFO_ID_COORD, blip);
                    int disp = Function.Call<int>(Hash.GET_BLIP_INFO_ID_DISPLAY, blip);
                    extraDetails.Add(string.Format("  s={0}: disp={1}, pos=({2:F0},{3:F0},{4:F0})", s, disp, c.X, c.Y, c.Z));
                }

                blip = Function.Call<int>(Hash.GET_NEXT_BLIP_INFO_ID, s);
            }
            if (cnt > 0)
            {
                spriteCounts.Add(s + ":" + cnt);
            }
        }

        bool onMission = Function.Call<bool>(Hash.GET_MISSION_FLAG);
        int prog = GetStatInt("TOTAL_PROGRESS_MADE");
        int mDone = GetStatInt("SP0_MISSIONS_PASSED");
        int fDone = GetStatInt("SP1_MISSIONS_PASSED");
        int tDone = GetStatInt("SP2_MISSIONS_PASSED");
        int hr = Function.Call<int>(Hash.GET_CLOCK_HOURS);
        int min = Function.Call<int>(Hash.GET_CLOCK_MINUTES);
        int interior = (player != null && player.Exists()) ? Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, player.Handle) : 0;

        var threads = new List<string>();
        foreach (string sn in CoreScriptNames)
        {
            int th = Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, Game.GenerateHash(sn));
            threads.Add(sn + "=" + th);
        }

        var allScripts = new List<string>();
        try
        {
            Function.Call(Hash.SCRIPT_THREAD_ITERATOR_RESET);
            int tid = Function.Call<int>(Hash.SCRIPT_THREAD_ITERATOR_GET_NEXT_THREAD_ID);
            int guard = 0;
            while (tid != 0 && guard < 256)
            {
                guard++;
                string sname = Function.Call<string>(Hash.GET_NAME_OF_SCRIPT_WITH_THIS_ID, tid);
                if (!string.IsNullOrEmpty(sname))
                {
                    allScripts.Add(sname);
                }
                tid = Function.Call<int>(Hash.SCRIPT_THREAD_ITERATOR_GET_NEXT_THREAD_ID);
            }
        }
        catch
        {
        }

        try
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Format("=== {0:HH:mm:ss} | Player={1} | OnMission={2} | Clock={3:D2}:{4:D2} | Int={5} | Dedup524={6} | TotalBlips={7} (<77:{8}) ===",
                DateTime.Now, who, onMission, hr, min, interior, deduped, totalBlips, blipsBefore77));
            sb.AppendLine(string.Format("Stats: Progress={0}%, Passed(M={1},F={2},T={3}) | Pos=({4:F1},{5:F1},{6:F1})",
                prog, mDone, fDone, tDone, pPos.X, pPos.Y, pPos.Z));
            sb.AppendLine("Threads: " + string.Join(", ", threads.ToArray()));
            if (allScripts.Count > 0)
            {
                sb.AppendLine("ActiveYsc: " + string.Join(", ", allScripts.ToArray()));
            }
            sb.AppendLine("SpriteCounts: " + string.Join(", ", spriteCounts.ToArray()));
            if (missionDetails.Count == 0)
            {
                sb.AppendLine("MissionBlips: NONE");
            }
            else
            {
                sb.AppendLine("MissionBlips:");
                foreach (string line in missionDetails) sb.AppendLine(line);
            }
            if (extraDetails.Count > 0)
            {
                sb.AppendLine("ExtraSample: " + string.Join(" | ", extraDetails.ToArray()));
            }
            File.AppendAllText(_logPath, sb.ToString());
        }
        catch
        {
        }

        if (showSubtitle)
        {
            if (foundCounts.Count == 0)
            {
                GTA.UI.Screen.ShowSubtitle(
                    string.Format("~y~{0}: No L/M/T blips active (Progress {1}%, Dedup={2})", who, prog, deduped),
                    5000);
            }
            else
            {
                var parts = new List<string>();
                foreach (var kv in foundCounts) parts.Add(kv.Key + "(" + kv.Value + ")");
                GTA.UI.Screen.ShowSubtitle(
                    string.Format("~g~{0}: ~w~{1} (Progress {2}%)", who, string.Join(", ", parts.ToArray()), prog),
                    5500);
            }
        }
    }

    private int _lastSwitchFollowupAtMs = -1;
    private int _lastAutoScanMs = 0;
    private int _lastStoryBlipCount = -1;

    private int CountStoryBlips()
    {
        int total = 0;
        foreach (int s in MissionLetterSprites)
        {
            int blip = Function.Call<int>(Hash.GET_FIRST_BLIP_INFO_ID, s);
            int guard = 0;
            while (Function.Call<bool>(Hash.DOES_BLIP_EXIST, blip) && guard < 32)
            {
                guard++;
                total++;
                blip = Function.Call<int>(Hash.GET_NEXT_BLIP_INFO_ID, s);
            }
        }
        return total;
    }

    private void OnTick(object sender, EventArgs e)
    {
        if (Game.IsPaused || Function.Call<bool>(Hash.GET_IS_LOADING_SCREEN_ACTIVE))
        {
            return;
        }

        EnforceMissionBlipsEveryTick();

        int now = Game.GameTime;
        string who = GetActiveCharacterName();
        if (!string.IsNullOrEmpty(_lastWho) && _lastWho != who)
        {
            _lastWho = who;
            _lastSwitchFollowupAtMs = now + 12000;
            WriteBlipCensusAndNotify(true);
        }
        else if (string.IsNullOrEmpty(_lastWho))
        {
            _lastWho = who;
        }

        if (_lastSwitchFollowupAtMs > 0 && now >= _lastSwitchFollowupAtMs)
        {
            _lastSwitchFollowupAtMs = -1;
            _lastStoryBlipCount = CountStoryBlips();
            WriteBlipCensusAndNotify(false);
        }

        if (!_initialLogged && now >= _initAtMs)
        {
            _initialLogged = true;
            _lastStoryBlipCount = CountStoryBlips();
            WriteBlipCensusAndNotify(false);
        }

        if (now - _lastAutoScanMs >= 5000)
        {
            _lastAutoScanMs = now;
            int cnt = CountStoryBlips();
            if (_lastStoryBlipCount >= 0 && cnt != _lastStoryBlipCount)
            {
                _lastStoryBlipCount = cnt;
                WriteBlipCensusAndNotify(false);
            }
            else if (_lastStoryBlipCount < 0)
            {
                _lastStoryBlipCount = cnt;
            }
        }

        bool f6 = Game.IsKeyPressed(Keys.F6);
        if (f6 && !_f6WasDown)
        {
            _f6WasDown = true;
            _lastStoryBlipCount = CountStoryBlips();
            WriteBlipCensusAndNotify(true);
        }
        else if (!f6)
        {
            _f6WasDown = false;
        }
    }
}
