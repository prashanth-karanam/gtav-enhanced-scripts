using System;
using System.IO;
using System.Windows.Forms;
using GTA;
using GTA.Native;

public class QuickSave : Script
{
    private Keys _saveKey = Keys.F5;
    private bool _showSubtitle = true;
    private int _cooldownUntilMs;

    public QuickSave()
    {
        LoadConfig();
        KeyDown += OnKeyDown;
        Interval = 100;
    }

    private void LoadConfig()
    {
        string iniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scripts", "QuickSave.ini");
        if (!File.Exists(iniPath))
        {
            iniPath = Path.Combine(Directory.GetCurrentDirectory(), "scripts", "QuickSave.ini");
        }
        if (!File.Exists(iniPath))
        {
            return;
        }

        foreach (string raw in File.ReadAllLines(iniPath))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#") || line.StartsWith("["))
            {
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq <= 0)
            {
                continue;
            }
            string k = line.Substring(0, eq).Trim();
            string v = line.Substring(eq + 1).Trim();
            if (k.Equals("SaveKey", StringComparison.OrdinalIgnoreCase))
            {
                Keys parsed;
                if (Enum.TryParse(v, true, out parsed))
                {
                    _saveKey = parsed;
                }
            }
            else if (k.Equals("ShowSubtitle", StringComparison.OrdinalIgnoreCase))
            {
                bool b;
                if (bool.TryParse(v, out b))
                {
                    _showSubtitle = b;
                }
            }
        }
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode != _saveKey)
        {
            return;
        }

        int now = Game.GameTime;
        if (now < _cooldownUntilMs)
        {
            return;
        }

        Ped player = (Game.Player != null) ? Game.Player.Character : null;
        if (player == null || !player.Exists() || player.IsDead || Game.IsCutsceneActive)
        {
            return;
        }

        if (Function.Call<bool>(Hash.GET_IS_LOADING_SCREEN_ACTIVE))
        {
            return;
        }

        _cooldownUntilMs = now + 1500;

        if (e.Shift)
        {
            Function.Call(Hash.SET_SAVE_MENU_ACTIVE, true);
            return;
        }

        if (Function.Call<bool>(Hash.IS_AUTO_SAVE_IN_PROGRESS))
        {
            if (_showSubtitle)
            {
                GTA.UI.Screen.ShowSubtitle("~y~Autosave already in progress...", 1800);
            }
            return;
        }

        Function.Call(Hash.DO_AUTO_SAVE);
        if (_showSubtitle)
        {
            GTA.UI.Screen.ShowSubtitle("~g~Autosave triggered.", 2000);
        }
    }
}
