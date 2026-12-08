using System;
using GTA;
using GTA.Math;
using GTA.Native;

/// <summary>
/// Moves GTA V's native top-left help instruction box (HUD_HELP_TEXT, component 10)
/// down to the left-middle of the screen so mod prompts (NPCInteractionMod F9,
/// house/business prompts, etc.) never overlap GTA6Hud's top-left health/stamina bars.
/// </summary>
public class HelpTextPositionFix : Script
{
    private const int HudComponentHelpText = 10;
    private const float VerticalShift = 0.33f;

    private bool _initialized;
    private float _targetX;
    private float _targetY;

    public HelpTextPositionFix()
    {
        Tick += OnTick;
        Aborted += OnAborted;
        Interval = 0;
    }

    private void InitializePosition()
    {
        // Reset first so reloading scripts (Insert) never accumulates offsets
        Function.Call(Hash.RESET_HUD_COMPONENT_VALUES, HudComponentHelpText);
        Vector3 orig = Function.Call<Vector3>(Hash.GET_HUD_COMPONENT_POSITION, HudComponentHelpText);
        _targetX = orig.X;
        _targetY = orig.Y + VerticalShift;
        if (_targetY > 0.55f)
        {
            _targetY = 0.35f;
        }
        _initialized = true;
    }

    private void OnTick(object sender, EventArgs e)
    {
        if (Game.IsPaused || Function.Call<bool>(Hash.GET_IS_LOADING_SCREEN_ACTIVE))
        {
            return;
        }

        if (!_initialized)
        {
            InitializePosition();
        }

        Function.Call(Hash.SET_HUD_COMPONENT_POSITION, HudComponentHelpText, _targetX, _targetY);
    }

    private void OnAborted(object sender, EventArgs e)
    {
        try
        {
            Function.Call(Hash.RESET_HUD_COMPONENT_VALUES, HudComponentHelpText);
        }
        catch
        {
        }
    }
}
