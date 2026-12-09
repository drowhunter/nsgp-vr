using System;
using HarmonyLib;
using Rewired;
using UnityEngine;

namespace NsgpVr {
// Keeps player 1 on the pad (button prompts, and NsgpWheel's input routing) when the mouse is
// nudged or one of the mod's hotkeys is pressed, as happens all the time with a headset on.
//
// The game shows keyboard prompts as soon as the mouse moves by a pixel, a mouse button is pressed
// or any key goes down (MouseControllerHide.Update), and pad prompts again only once the pad is used.
// NsgpWheel, when installed, replaces that Update and switches player 1 between Keyboard, Gamepad and
// Wheel in its own Switch(Mode) on the same triggers (mouse moved 4 px, any key). While player 1 has
// a pad, mouse movement and the mod's hotkeys no longer count; a mouse click or any other key still
// switches to the keyboard.
static class PadPrompts {
    static bool Active() {
        if (!Plugin.C.PadPrompts.Value || !ReInput.isReady) return false;
        var p = ReInput.players.GetPlayer(0);
        return p != null && p.controllers.joystickCount > 0;
    }

    // Rewired reads the keyboard on its own, so its "key down" frame can differ from Unity's: count a
    // hotkey that is held or was released this frame.
    static bool ModKey(KeyCode k) => k != KeyCode.None && (Input.GetKey(k) || Input.GetKeyUp(k));
    static bool ModKeyActive() {
        var c = Plugin.C;
        return ModKey(c.MenuKey.Value) || ModKey(c.RecenterKey.Value) || ModKey(c.ToggleRaceVrKey.Value) || ModKey(c.DumpKey.Value)
            || Binds.KeyActive(ModKey);
    }

    static bool Clicked() => Input.GetMouseButton(0) || Input.GetMouseButton(1);

    // A switch to keyboard that only a mouse movement or a mod hotkey can explain.
    static bool Spurious() {
        if (!Active() || Clicked()) return false;
        return ModKeyActive() || !ReInput.controllers.Keyboard.GetAnyButton();
    }

    // The game's own switch (without NsgpWheel).
    [HarmonyPatch(typeof(MouseControllerHide), "Update")]
    static class GameSwitch {
        static readonly AccessTools.FieldRef<MouseControllerHide, Vector3> OldMousePos = AccessTools.FieldRefAccess<MouseControllerHide, Vector3>("oldMousePos");
        static readonly AccessTools.FieldRef<MouseControllerHide, Canvas> HintCanvas = AccessTools.FieldRefAccess<MouseControllerHide, Canvas>("canvas");
        static readonly AccessTools.FieldRef<MouseControllerHide, bool> DebugVisibility = AccessTools.FieldRefAccess<MouseControllerHide, bool>("debugVisibility");

        static void Prefix(MouseControllerHide __instance, out int __state) {
            __state = TWK.MouseControllerHide;
            if (Active()) OldMousePos(__instance) = Input.mousePosition;
        }

        static void Postfix(MouseControllerHide __instance, int __state) {
            if (__state != 1 || TWK.MouseControllerHide != 0 || !Spurious()) return;
            TWK.MouseControllerHide = 1;
            var canvas = HintCanvas(__instance);
            if (canvas != null) canvas.enabled = DebugVisibility(__instance) && TWK.HasKeyboard == 1 && TWK.RunningOnMobile == 0;
        }
    }

    // NsgpWheel's switch; patched by hand because it is another plugin's private method.
    internal static void PatchWheel(Harmony h) {
        var t = AccessTools.TypeByName("NsgpWheel.Plugin");
        var m = t != null ? AccessTools.Method(t, "Switch") : null;
        if (m == null) return;
        modeField = AccessTools.Field(t, "Mode");
        wheelInstance = AccessTools.Field(t, "P");
        wheelSetup = AccessTools.Field(t, "Setup");
        h.Patch(m, prefix: new HarmonyMethod(typeof(PadPrompts), nameof(WheelSwitchPrefix)));
        Plugin.Log("[NSGPVR] NsgpWheel found: mouse movement and VR hotkeys keep player 1 on the pad");
    }
    static System.Reflection.FieldInfo modeField, wheelInstance, wheelSetup;

    // NsgpWheel's setup panel is open. It is drawn on the desktop window only, so the headset
    // has to show the virtual screen (and a cursor on it) while it is up.
    internal static bool WheelSetupOpen {
        get {
            try {
                var p = wheelInstance?.GetValue(null);
                return p != null && wheelSetup != null && (bool)wheelSetup.GetValue(p);
            } catch { return false; }
        }
    }
    const int WheelKeyboard = 0; // NsgpWheel.Mode { Keyboard, Gamepad, Wheel }

    static bool WheelSwitchPrefix(object __instance, object[] __args) {
        if (Convert.ToInt32(__args[0]) != WheelKeyboard) return true;
        if (modeField == null || Convert.ToInt32(modeField.GetValue(__instance)) == WheelKeyboard) return true;
        return !Spurious();
    }
}
}
