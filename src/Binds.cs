using System;
using System.Collections;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;

namespace NsgpVr {
// Bindable actions: aim the side mirrors up, down, outward and inward, and move between the settings
// menu's tabs (read by Menu while it is open). Each takes one key or button,
// set in the settings menu by pressing it. A binding is saved as
//   Key:<Unity KeyCode>          keyboard, or a joystick button Unity sees (Joystick2Button5)
//   Pad:<Xbox button>            an Xbox pad read through XInput (DPadUp, A, LB, ...)
//   Wheel:<device id>:<button>   a DirectInput wheel or button box read through NsgpWheel, if installed
// Holding the button repeats the step.
internal sealed class Binds : MonoBehaviour {
    internal static Binds I;

    sealed class Act {
        public string Label;
        public ConfigEntry<string> E;
        public System.Action Run;
        public bool held;
        public float repeatAt;
    }
    Act[] acts;

    // Capture: the next new press anywhere becomes the binding.
    ConfigEntry<string> capturing;
    float captureUntil;
    readonly System.Collections.Generic.HashSet<string> heldAtStart = new System.Collections.Generic.HashSet<string>();
    string candidate; int candidateFrame;
    int endedFrame = -10;
    // Also true just after a capture ends, so the menu doesn't take the press that made the binding.
    internal static bool Capturing => I != null && (I.capturing != null || Time.frameCount - I.endedFrame <= 1);

    void Awake() {
        I = this;
        var c = Plugin.C;
        acts = new[] {
            new Act { Label = "up", E = c.MirrorUpButton, Run = () => Nudge(c.MirrorTilt, 1f, -30f, 30f) },
            new Act { Label = "down", E = c.MirrorDownButton, Run = () => Nudge(c.MirrorTilt, -1f, -30f, 30f) },
            new Act { Label = "outward", E = c.MirrorOutButton, Run = () => Nudge(c.MirrorOutward, 1f, -30f, 60f) },
            new Act { Label = "inward", E = c.MirrorInButton, Run = () => Nudge(c.MirrorOutward, -1f, -30f, 60f) },
        };
    }

    // The mirrors read these every frame, so a change shows at once; the config file saves it.
    static void Nudge(ConfigEntry<float> e, float step, float min, float max) {
        e.Value = Mathf.Clamp(Mathf.Round(e.Value + step), min, max);
        Plugin.Log($"[NSGPVR] mirror {e.Definition.Key} {e.Value:F0}");
    }

    void Update() {
        if (capturing != null) { Capture(); return; }
        foreach (var a in acts) {
            bool down = Held(a.E.Value);
            if (down && !a.held) { a.Run(); a.repeatAt = Time.unscaledTime + 0.4f; }
            else if (down && Time.unscaledTime >= a.repeatAt) { a.Run(); a.repeatAt = Time.unscaledTime + 0.08f; }
            a.held = down;
        }
    }

    // ---- capture ----

    internal void StartCapture(ConfigEntry<string> e) {
        capturing = e;
        captureUntil = Time.unscaledTime + 8f;
        candidate = null;
        heldAtStart.Clear();
        foreach (var b in AllHeld()) heldAtStart.Add(b);   // the Enter or A that started it
        Plugin.Log($"[NSGPVR] binding {e.Definition.Key}: waiting for a key or button");
    }

    void EndCapture(string binding) {
        if (binding != null) {
            capturing.Value = binding;
            Plugin.Log($"[NSGPVR] bound {capturing.Definition.Key} = {binding}");
        } else Plugin.Log($"[NSGPVR] binding {capturing.Definition.Key} cancelled");
        // The press that made the binding must not also nudge the mirror.
        foreach (var a in acts) { a.held = Held(a.E.Value); a.repeatAt = float.PositiveInfinity; }
        capturing = null;
        endedFrame = Time.frameCount;
    }

    void Capture() {
        if (Input.GetKeyDown(KeyCode.Escape) || Time.unscaledTime > captureUntil) { EndCapture(null); return; }
        heldAtStart.RemoveWhere(b => !Held(b));
        // An Xbox pad or a wheel also shows up as a Unity joystick, sometimes a frame earlier. Prefer the
        // XInput and DirectInput readings: hold a Unity joystick button a few frames before taking it.
        string best = null; int rank = 0;
        foreach (var b in AllHeld()) {
            if (heldAtStart.Contains(b)) continue;
            int r = b.StartsWith("Pad:") ? 4 : b.StartsWith("Wheel:") ? 3 : IsJoystick(b) ? 1 : 2;
            if (r > rank) { best = b; rank = r; }
        }
        if (best == null) { candidate = null; return; }
        if (rank != 1) { EndCapture(best); return; }
        if (candidate != best) { candidate = best; candidateFrame = Time.frameCount; }
        else if (Time.frameCount - candidateFrame >= 4) EndCapture(best);
    }

    static bool IsJoystick(string b) => b.StartsWith("Key:Joystick");

    // Everything held right now, as bindings.
    static System.Collections.Generic.IEnumerable<string> AllHeld() {
        ushort pad = Menu.PadButtons;
        foreach (var p in PadNames) if ((pad & p.Key) != 0) yield return "Pad:" + p.Value;
        foreach (var w in Wheel.HeldButtons()) yield return w;
        if (Input.anyKey) foreach (KeyCode k in Enum.GetValues(typeof(KeyCode))) {
            if (k == KeyCode.None || k == KeyCode.Escape || (k >= KeyCode.Mouse0 && k < KeyCode.Joystick1Button0)) continue;   // mouse, and "any joystick"
            if (Input.GetKey(k)) yield return "Key:" + k;
        }
    }

    // Buttons mapped in NsgpWheel's setup, as XInput button bits, so a wheel can work the settings menu.
    internal static ushort WheelMenuButtons(bool menuOpen) => Wheel.MenuButtons(menuOpen);

    // ---- reading a binding ----

    static readonly System.Collections.Generic.KeyValuePair<ushort, string>[] PadNames = {
        P(0x0001, "DPadUp"), P(0x0002, "DPadDown"), P(0x0004, "DPadLeft"), P(0x0008, "DPadRight"),
        P(0x0010, "Start"), P(0x0020, "Back"), P(0x0040, "LeftStick"), P(0x0080, "RightStick"),
        P(0x0100, "LB"), P(0x0200, "RB"), P(0x1000, "A"), P(0x2000, "B"), P(0x4000, "X"), P(0x8000, "Y"),
    };
    static System.Collections.Generic.KeyValuePair<ushort, string> P(ushort b, string n) => new System.Collections.Generic.KeyValuePair<ushort, string>(b, n);

    internal static bool Held(string b) {
        if (string.IsNullOrEmpty(b)) return false;
        if (b.StartsWith("Key:")) { KeyCode k; return TryKey(b, out k) && Input.GetKey(k); }
        if (b.StartsWith("Pad:")) {
            var n = b.Substring(4);
            foreach (var p in PadNames) if (p.Value == n) return (Menu.PadButtons & p.Key) != 0;
            return false;
        }
        if (b.StartsWith("Wheel:")) return Wheel.Held(b);
        return false;
    }

    static bool TryKey(string b, out KeyCode k) {
        k = KeyCode.None;
        try { k = (KeyCode)Enum.Parse(typeof(KeyCode), b.Substring(4), true); return k != KeyCode.None; } catch { return false; }
    }

    static bool KeyBound(ConfigEntry<string> e, Func<KeyCode, bool> held) {
        KeyCode k;
        return e.Value != null && e.Value.StartsWith("Key:") && TryKey(e.Value, out k) && k < KeyCode.Mouse0 && held(k);
    }

    // Keyboard bindings, for keeping the game's pad prompts when one is pressed.
    internal static bool KeyActive(Func<KeyCode, bool> held) {
        if (I == null) return false;
        foreach (var a in I.acts) if (KeyBound(a.E, held)) return true;
        return VrRig.I != null && VrRig.I.MenuOpen && (KeyBound(Plugin.C.MenuPrevTabButton, held) || KeyBound(Plugin.C.MenuNextTabButton, held));
    }

    // How a binding reads in the menu.
    internal static string Describe(ConfigEntry<string> e) {
        if (I != null && I.capturing == e) return "press a key or button (Esc cancels)";
        var b = e.Value;
        if (string.IsNullOrEmpty(b)) return "none";
        if (b.StartsWith("Pad:")) return "Xbox " + b.Substring(4);
        if (b.StartsWith("Wheel:")) return Wheel.Describe(b);
        KeyCode k;
        if (b.StartsWith("Key:") && TryKey(b, out k)) {
            var s = k.ToString();
            if (s.StartsWith("Joystick")) {
                // Joystick2Button5 -> Joystick 2 button 6 (numbered from 1, as Windows shows them)
                int at = s.IndexOf("Button", StringComparison.Ordinal);
                int n; if (at > 8 && int.TryParse(s.Substring(at + 6), out n)) return "Joystick " + s.Substring(8, at - 8) + " button " + (n + 1);
            }
            return s;
        }
        return b;
    }

    // ---- NsgpWheel's DirectInput devices, read by reflection (it is a separate, optional plugin) ----
    static class Wheel {
        static bool looked;
        static FieldInfo pluginP, hardwareF, devicesF, idF, nameF, buttonsF, connectedF;

        static IDictionary Devices() {
            if (!looked) {
                looked = true;
                try {
                    var pt = HarmonyLib.AccessTools.TypeByName("NsgpWheel.Plugin");
                    var ht = HarmonyLib.AccessTools.TypeByName("NsgpWheel.Hardware");
                    var dt = HarmonyLib.AccessTools.TypeByName("NsgpWheel.Device");
                    if (pt != null && ht != null && dt != null) {
                        pluginP = HarmonyLib.AccessTools.Field(pt, "P");
                        hardwareF = HarmonyLib.AccessTools.Field(pt, "Hardware");
                        devicesF = HarmonyLib.AccessTools.Field(ht, "Devices");
                        idF = HarmonyLib.AccessTools.Field(dt, "Id");
                        nameF = HarmonyLib.AccessTools.Field(dt, "Name");
                        buttonsF = HarmonyLib.AccessTools.Field(dt, "Buttons");
                        FindMenuReaders(pt);
                        connectedF = HarmonyLib.AccessTools.Field(dt, "Connected");
                    }
                    if (devicesF == null || buttonsF == null) pluginP = null;
                    else Plugin.Log("[NSGPVR] reading wheel buttons through NsgpWheel");
                } catch (Exception ex) { pluginP = null; Plugin.Log("[NSGPVR] NsgpWheel buttons unavailable: " + ex.Message); }
            }
            if (pluginP == null) return null;
            try {
                var p = pluginP.GetValue(null);
                var h = p == null ? null : hardwareF.GetValue(p);
                return h == null ? null : devicesF.GetValue(h) as IDictionary;
            } catch { return null; }
        }

        // The Xbox buttons the player mapped in NsgpWheel's setup, as its own setup menu reads them.
        static MethodInfo menuInputM, btnM;
        static object owner;
        static Func<int> menuInput;
        static Func<string, bool, bool> btn;

        static void FindMenuReaders(Type pt) {
            menuInputM = HarmonyLib.AccessTools.Method(pt, "MenuInput", Type.EmptyTypes);
            btnM = HarmonyLib.AccessTools.Method(pt, "Btn", new[] { typeof(string), typeof(bool) });
        }

        static bool Readers() {
            if (Devices() == null) return false;
            var p = pluginP.GetValue(null);
            if (p != owner) {
                owner = p; menuInput = null; btn = null;
                try {
                    if (menuInputM != null) menuInput = (Func<int>)Delegate.CreateDelegate(typeof(Func<int>), p, menuInputM);
                    if (btnM != null) btn = (Func<string, bool, bool>)Delegate.CreateDelegate(typeof(Func<string, bool, bool>), p, btnM);
                } catch (Exception ex) { Plugin.Log("[NSGPVR] NsgpWheel menu buttons unavailable: " + ex.Message); }
                if (menuInput != null && btn != null) Plugin.Log("[NSGPVR] settings menu reads the buttons mapped in NsgpWheel");
            }
            return btn != null;
        }

        // NsgpWheel's MenuInput bits: up, down, left, right, accept, back, previous tab, next tab.
        static readonly ushort[] MenuBits = { 0x0001, 0x0002, 0x0004, 0x0008, 0x1000, 0x2000, 0x0100, 0x0200 };

        internal static ushort MenuButtons(bool menuOpen) {
            try {
                if (!Readers()) return 0;
                ushort b = 0;
                if (btn("LS", false)) b |= 0x0040;
                if (btn("RS", false)) b |= 0x0080;
                if (!menuOpen) return b;
                if (btn("X", false)) b |= 0x4000;
                int keys = menuInput != null ? menuInput() : 0;
                for (int i = 0; i < MenuBits.Length; i++) if ((keys & (1 << i)) != 0) b |= MenuBits[i];
                return b;
            } catch { return 0; }
        }

        internal static System.Collections.Generic.IEnumerable<string> HeldButtons() {
            var devs = Devices();
            if (devs == null) yield break;
            foreach (var d in devs.Values) {
                if (!(bool)connectedF.GetValue(d)) continue;
                var bs = (byte[])buttonsF.GetValue(d);
                for (int i = 0; i < bs.Length; i++) if (bs[i] != 0) yield return "Wheel:" + idF.GetValue(d) + ":" + i;
            }
        }

        static object Find(string b, out int button) {
            button = -1;
            int at = b.LastIndexOf(':');
            if (at <= 6 || !int.TryParse(b.Substring(at + 1), out button)) return null;
            var devs = Devices();
            if (devs == null) return null;
            var id = b.Substring(6, at - 6);
            foreach (var d in devs.Values) if (string.Equals((string)idF.GetValue(d), id, StringComparison.OrdinalIgnoreCase)) return d;
            return null;
        }

        internal static bool Held(string b) {
            int n; var d = Find(b, out n);
            if (d == null || !(bool)connectedF.GetValue(d)) return false;
            var bs = (byte[])buttonsF.GetValue(d);
            return n >= 0 && n < bs.Length && bs[n] != 0;
        }

        internal static string Describe(string b) {
            int n; var d = Find(b, out n);
            int at = b.LastIndexOf(':');
            if (n < 0 && at > 6) int.TryParse(b.Substring(at + 1), out n);
            var name = d != null ? (string)nameF.GetValue(d) : "Wheel (not connected)";
            return name + " button " + (n + 1);
        }
    }
}
}
