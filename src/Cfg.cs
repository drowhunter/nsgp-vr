using BepInEx.Configuration;
using UnityEngine;

namespace NsgpVr {
internal sealed class Cfg {
    // General
    public readonly ConfigEntry<bool> Enabled;
    public readonly ConfigEntry<float> RenderScale;
    public readonly ConfigEntry<KeyCode> RecenterKey, ToggleRaceVrKey, DumpKey, MenuKey;
    // Virtual screen
    public readonly ConfigEntry<float> ScreenDistance, ScreenWidth, ScreenHeight;
    public readonly ConfigEntry<bool> ScreenFlipY, ScreenCursor;
    public readonly ConfigEntry<Color> ScreenBackground;
    // Race view
    public readonly ConfigEntry<bool> RaceVr, FollowPitch;
    public readonly ConfigEntry<float> WorldScale, SeatUp, SeatForward, PositionSmoothing;
    // HUD
    public readonly ConfigEntry<bool> HudPanel;
    public readonly ConfigEntry<float> HudDistance, HudWidth, HudHeight, HudTilt;
    // Mirrors
    public readonly ConfigEntry<bool> Mirrors;
    public readonly ConfigEntry<int> MirrorResolution;
    public readonly ConfigEntry<float> MirrorFov, MirrorOutward, MirrorTilt;
    public readonly ConfigEntry<string> MirrorUpButton, MirrorDownButton, MirrorOutButton, MirrorInButton, MenuPrevTabButton, MenuNextTabButton;
    // Rear-view mirror
    public readonly ConfigEntry<bool> RearView, MenuPadCombo, PadPrompts, ConfirmQuit, ClipCursor;
    public readonly ConfigEntry<int> RearViewResolution;
    public readonly ConfigEntry<float> RearViewWidth, RearViewFov, RearViewTilt, RearViewGap;
    // Debug
    public readonly ConfigEntry<bool> StatusFile, VerboseLog, NoXr;
    public readonly ConfigEntry<int> Layout;

    public Cfg(ConfigFile c) {
        Enabled = c.Bind("General", "Enabled", true, "Start OpenXR when the game starts.");
        RenderScale = c.Bind("General", "RenderScale", 1f, new ConfigDescription("Eye texture resolution scale.", new AcceptableValueRange<float>(0.5f, 2f)));
        RecenterKey = c.Bind("General", "RecenterKey", KeyCode.F2, "Recenter the view.");
        ToggleRaceVrKey = c.Bind("General", "ToggleRaceVrKey", KeyCode.F4, "Switch the race view between 6DOF and the virtual screen (only works during a race).");
        MenuKey = c.Bind("General", "MenuKey", KeyCode.F3, "Open the in-headset settings menu (arrow keys or numpad 8/2/4/6 to adjust, Enter toggles, Backspace resets).");
        MenuPadCombo = c.Bind("General", "MenuPadCombo", true, "Clicking both sticks of an Xbox pad opens and closes the settings menu (D-pad adjusts, A toggles, X resets, B closes).");
        PadPrompts = c.Bind("General", "PadPrompts", true, "While a pad is connected, keep the game's controller button prompts: mouse movement and the mod's hotkeys no longer switch them to keyboard prompts (a mouse click or any other key still does).");
        ConfirmQuit = c.Bind("General", "ConfirmQuit", true, "On the title screen, Back (B, Escape) quits to desktop only when pressed twice within 3 seconds; the first press shows a warning.");
        ClipCursor = c.Bind("General", "ClipCursor", true, "While the game window has focus, keep the mouse inside it so a stray click can't move focus to another window. Released when the game loses focus.");
        DumpKey = c.Bind("Debug", "DumpKey", KeyCode.None, "Write every camera and canvas to the log (a debugging aid; no key by default).");

        ScreenDistance = c.Bind("VirtualScreen", "Distance", 2.2f, "Metres in front of you.");
        ScreenWidth = c.Bind("VirtualScreen", "Width", 3.2f, "Metres; height follows the window's aspect ratio.");
        ScreenHeight = c.Bind("VirtualScreen", "Height", 0f, "Metres above eye level of the screen centre.");
        ScreenCursor = c.Bind("VirtualScreen", "MouseCursor", true, "Draw the mouse cursor on the virtual screen (Windows draws it over the window, so the copied picture has none).");
        ScreenFlipY = c.Bind("VirtualScreen", "FlipY", true, "Flip the captured window vertically (needed on Direct3D).");
        ScreenBackground = c.Bind("VirtualScreen", "Background", new Color(0.02f, 0.02f, 0.03f, 1f), "Colour around the screen.");

        RaceVr = c.Bind("Race", "Enabled", true, "Use the 6DOF stereo view for the race camera.");
        FollowPitch = c.Bind("Race", "FollowPitch", false, "Let the view pitch with the camera (off: yaw only, more comfortable).");
        WorldScale = c.Bind("Race", "WorldScale", 1f, new ConfigDescription("Head movement scale; above 1 makes the world feel smaller.", new AcceptableValueRange<float>(0.1f, 10f)));
        SeatUp = c.Bind("Race", "SeatUp", 0f, "Raise or lower the view (game units).");
        SeatForward = c.Bind("Race", "SeatForward", 0f, "Move the view forward or back (game units).");
        PositionSmoothing = c.Bind("Race", "PositionSmoothing", 0f, new ConfigDescription("0 follows the camera exactly; higher smooths bumps.", new AcceptableValueRange<float>(0f, 0.95f)));

        HudPanel = c.Bind("HUD", "Enabled", true, "Show the race HUD on a floating panel.");
        HudDistance = c.Bind("HUD", "Distance", 1.6f, "Metres in front of you.");
        HudWidth = c.Bind("HUD", "Width", 1.6f, "Metres.");
        HudHeight = c.Bind("HUD", "Height", 0.1f, "Metres relative to eye level (of the panel's centre).");
        HudTilt = c.Bind("HUD", "Tilt", 5f, "Degrees the panel leans back.");

        Mirrors = c.Bind("Mirrors", "Enabled", true, "Working side mirrors in the cockpit view.");
        MirrorResolution = c.Bind("Mirrors", "Resolution", 384, new ConfigDescription("Width in pixels of each mirror's picture.", new AcceptableValueRange<int>(64, 2048)));
        MirrorFov = c.Bind("Mirrors", "FieldOfView", 60f, new ConfigDescription("Horizontal field of view of each mirror in degrees (a flat mirror of this size shows about 10).", new AcceptableValueRange<float>(10f, 120f)));
        MirrorTilt = c.Bind("Mirrors", "Tilt", -2f, new ConfigDescription("Degrees each mirror's view looks up (positive) or down (negative) from level.", new AcceptableValueRange<float>(-30f, 30f)));
        const string bindHelp = " Set it in the settings menu (select it, press A or Enter, then press the key or button). Saved as Key:<Unity KeyCode>, Pad:<Xbox button> or Wheel:<device id>:<button number from 0>; empty for none.";
        MirrorUpButton = c.Bind("Mirrors", "TiltUpButton", "", "Key or button that aims both side mirrors up by 1 degree (hold to repeat)." + bindHelp);
        MirrorDownButton = c.Bind("Mirrors", "TiltDownButton", "", "Key or button that aims both side mirrors down by 1 degree." + bindHelp);
        MirrorOutButton = c.Bind("Mirrors", "OutwardButton", "", "Key or button that turns both side mirrors outward by 1 degree." + bindHelp);
        MirrorInButton = c.Bind("Mirrors", "InwardButton", "", "Key or button that turns both side mirrors inward by 1 degree." + bindHelp);
        MenuPrevTabButton = c.Bind("General", "MenuPreviousTabButton", "", "Extra key or button that moves to the previous tab of the settings menu, besides [, PageUp and LB." + bindHelp);
        MenuNextTabButton = c.Bind("General", "MenuNextTabButton", "", "Extra key or button that moves to the next tab of the settings menu, besides ], Tab, PageDown and RB." + bindHelp);
        MirrorOutward = c.Bind("Mirrors", "Outward", 20f, new ConfigDescription("Degrees each mirror's view is turned outward, away from the car's own sidepods.", new AcceptableValueRange<float>(-30f, 60f)));

        RearView = c.Bind("RearView", "Enabled", true, "Floating rear-view mirror above the race HUD.");
        RearViewWidth = c.Bind("RearView", "Width", 0.7f, new ConfigDescription("Metres.", new AcceptableValueRange<float>(0.2f, 2f)));
        RearViewGap = c.Bind("RearView", "Height", 0.05f, new ConfigDescription("Metres between the top of the HUD and the mirror.", new AcceptableValueRange<float>(-1f, 1f)));
        RearViewFov = c.Bind("RearView", "FieldOfView", 60f, new ConfigDescription("Horizontal field of view in degrees.", new AcceptableValueRange<float>(20f, 140f)));
        RearViewTilt = c.Bind("RearView", "Tilt", -2f, new ConfigDescription("Degrees the view looks up (positive) or down (negative) from level.", new AcceptableValueRange<float>(-30f, 30f)));
        RearViewResolution = c.Bind("RearView", "Resolution", 768, new ConfigDescription("Width in pixels of the picture.", new AcceptableValueRange<int>(128, 2048)));

        StatusFile = c.Bind("Debug", "StatusFile", true, "Write BepInEx/nsgpvr_state.json once a second (used by the test scripts).");
        VerboseLog = c.Bind("Debug", "VerboseLog", true, "Log a status line once a second.");
        NoXr = c.Bind("Debug", "NoXr", false, "Skip OpenXR but keep the test hooks (baseline screenshots).");
        Layout = c.Bind("General", "LayoutVersion", 0, "Set by the mod: which default layout updates have been applied to this file.");

        // Layout 1: the HUD panel is smaller and higher by default (2.0 m wide at 0.15 m below eye level
        // put its bottom corners in front of the side mirrors). Move a file still on the old defaults.
        if (Layout.Value < 1) {
            if (Mathf.Approximately(HudWidth.Value, 2f) && Mathf.Approximately(HudHeight.Value, -0.15f)) {
                HudWidth.Value = (float)HudWidth.DefaultValue;
                HudHeight.Value = (float)HudHeight.DefaultValue;
                Plugin.Log($"[NSGPVR] HUD panel moved to the new default size: {HudWidth.Value} m wide, {HudHeight.Value} m");
            }
            Layout.Value = 1;
        }
        // Layout 2: the hotkeys left F6-F11, which OpenXR tools such as OFXR-Bridge take first (its pause,
        // capture, logging and settings keys). Keys still on the old defaults move; changed ones stay.
        if (Layout.Value < 2) {
            Move(RecenterKey, KeyCode.F12);
            Move(MenuKey, KeyCode.F7);
            Move(ToggleRaceVrKey, KeyCode.F9);
            Move(DumpKey, KeyCode.F10);
            Layout.Value = 2;
        }
    }

    static void Move(ConfigEntry<KeyCode> e, KeyCode oldDefault) {
        if (e.Value != oldDefault) return;
        e.Value = (KeyCode)e.DefaultValue;
        Plugin.Log($"[NSGPVR] {e.Definition.Key} moved from {oldDefault} to {e.Value}");
    }
}
}
