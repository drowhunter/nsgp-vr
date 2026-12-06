using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;

namespace NsgpVr {
// In-headset settings menu: a panel in front of you, in the virtual screen and in the race view.
// MenuKey (F8), or clicking both sticks of an Xbox pad, opens and closes it. Up/Down (numpad 8/2,
// D-pad) pick a setting, Left/Right (numpad 4/6, D-pad) change it (hold to repeat), Enter (A) toggles
// or runs, Backspace (X) resets to the default, B closes. Changes apply at once and are saved to the
// config file. The pad is read through XInput directly, so it works whatever the game does with it.
internal sealed class Menu : MonoBehaviour {
    internal bool Open;

    abstract class Item {
        public string Label;
        public virtual bool Selectable => true;
        public abstract string Value { get; }
        public virtual void Change(int dir) { }
        public virtual void Activate() { Change(1); }
        public virtual void Reset() { }
    }
    sealed class Header : Item { public override bool Selectable => false; public override string Value => ""; }
    sealed class Action : Item {
        public System.Action Run;
        public override string Value => "";
        public override void Activate() { Run(); }
    }
    sealed class Bool : Item {
        public ConfigEntry<bool> E; public System.Action Changed;
        public override string Value => E.Value ? "On" : "Off";
        public override void Change(int dir) { E.Value = !E.Value; Changed?.Invoke(); }
        public override void Reset() { E.Value = (bool)E.DefaultValue; Changed?.Invoke(); }
    }
    sealed class Float : Item {
        public ConfigEntry<float> E; public float Step, Min, Max; public string Unit = "";
        public override string Value => E.Value.ToString(Step < 0.1f ? "0.00" : Step < 1f ? "0.0" : "0") + Unit;
        public override void Change(int dir) { E.Value = Mathf.Clamp((float)Math.Round((E.Value + dir * Step) / Step) * Step, Min, Max); }
        public override void Activate() { }
        public override void Reset() { E.Value = (float)E.DefaultValue; }
    }
    sealed class Int : Item {
        public ConfigEntry<int> E; public int Step, Min, Max;
        public override string Value => E.Value.ToString();
        public override void Change(int dir) { E.Value = Mathf.Clamp(E.Value + dir * Step, Min, Max); }
        public override void Activate() { }
        public override void Reset() { E.Value = (int)E.DefaultValue; }
    }

    readonly List<Item> items = new List<Item>();
    int sel;
    float repeatAt;
    Canvas canvas;
    Text text;
    const int Rows = 15;

    void Awake() {
        var c = Plugin.C;
        System.Action hud = () => VrRig.I?.RefreshHud();
        Head("Side mirrors");
        items.Add(new Bool { Label = "Side mirrors", E = c.Mirrors });
        items.Add(new Float { Label = "Field of view", E = c.MirrorFov, Step = 5f, Min = 10f, Max = 120f, Unit = "°" });
        items.Add(new Float { Label = "Turned outward", E = c.MirrorOutward, Step = 1f, Min = -30f, Max = 60f, Unit = "°" });
        items.Add(new Float { Label = "Tilt (up +, down -)", E = c.MirrorTilt, Step = 1f, Min = -30f, Max = 30f, Unit = "°" });
        items.Add(new Int { Label = "Resolution", E = c.MirrorResolution, Step = 64, Min = 64, Max = 2048 });
        Head("Rear-view mirror");
        items.Add(new Bool { Label = "Rear-view mirror", E = c.RearView });
        items.Add(new Float { Label = "Width", E = c.RearViewWidth, Step = 0.05f, Min = 0.2f, Max = 2f, Unit = " m" });
        items.Add(new Float { Label = "Height above HUD", E = c.RearViewGap, Step = 0.02f, Min = -1f, Max = 1f, Unit = " m" });
        items.Add(new Float { Label = "Field of view", E = c.RearViewFov, Step = 5f, Min = 20f, Max = 140f, Unit = "°" });
        items.Add(new Float { Label = "Tilt (up +, down -)", E = c.RearViewTilt, Step = 1f, Min = -30f, Max = 30f, Unit = "°" });
        items.Add(new Int { Label = "Resolution", E = c.RearViewResolution, Step = 128, Min = 128, Max = 2048 });
        Head("HUD panel");
        items.Add(new Bool { Label = "HUD panel", E = c.HudPanel, Changed = hud });
        items.Add(new Float { Label = "Distance", E = c.HudDistance, Step = 0.05f, Min = 0.3f, Max = 5f, Unit = " m" });
        items.Add(new Float { Label = "Width", E = c.HudWidth, Step = 0.05f, Min = 0.3f, Max = 5f, Unit = " m" });
        items.Add(new Float { Label = "Height", E = c.HudHeight, Step = 0.02f, Min = -2f, Max = 2f, Unit = " m" });
        items.Add(new Float { Label = "Tilt", E = c.HudTilt, Step = 1f, Min = -45f, Max = 45f, Unit = "°" });
        Head("Race view");
        items.Add(new Action { Label = "Recenter view", Run = () => VrRig.I?.Recenter() });
        items.Add(new Float { Label = "World scale", E = c.WorldScale, Step = 0.05f, Min = 0.1f, Max = 10f });
        items.Add(new Float { Label = "Seat up", E = c.SeatUp, Step = 0.02f, Min = -2f, Max = 2f });
        items.Add(new Float { Label = "Seat forward", E = c.SeatForward, Step = 0.02f, Min = -2f, Max = 2f });
        items.Add(new Bool { Label = "Follow pitch", E = c.FollowPitch });
        items.Add(new Float { Label = "Position smoothing", E = c.PositionSmoothing, Step = 0.05f, Min = 0f, Max = 0.95f });
        Head("Virtual screen");
        items.Add(new Float { Label = "Distance", E = c.ScreenDistance, Step = 0.1f, Min = 0.5f, Max = 10f, Unit = " m" });
        items.Add(new Float { Label = "Width", E = c.ScreenWidth, Step = 0.1f, Min = 0.5f, Max = 10f, Unit = " m" });
        items.Add(new Float { Label = "Height", E = c.ScreenHeight, Step = 0.05f, Min = -3f, Max = 3f, Unit = " m" });
        sel = 1;
    }

    void Head(string label) { items.Add(new Header { Label = label }); }

    void Build() {
        var go = new GameObject("NsgpVrMenu", typeof(RectTransform));
        go.layer = VrRig.Layer;
        go.transform.SetParent(VrRig.I.Rig, false);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 500;
        go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        ((RectTransform)go.transform).sizeDelta = new Vector2(900f, 640f);
        var bg = new GameObject("Background", typeof(RectTransform));
        bg.layer = VrRig.Layer;
        bg.transform.SetParent(go.transform, false);
        var bi = bg.AddComponent<Image>();
        bi.color = new Color(0.03f, 0.04f, 0.07f, 0.92f);
        bi.raycastTarget = false;
        Stretch((RectTransform)bg.transform, 0f);
        var tg = new GameObject("Text", typeof(RectTransform));
        tg.layer = VrRig.Layer;
        tg.transform.SetParent(go.transform, false);
        text = tg.AddComponent<Text>();
        text.font = LoadFont();
        text.fontSize = 30;
        text.lineSpacing = 1.05f;
        text.supportRichText = true;
        text.color = Color.white;
        text.alignment = TextAnchor.UpperLeft;
        text.raycastTarget = false;
        Stretch((RectTransform)tg.transform, 28f);
        go.SetActive(false);
    }

    static Font LoadFont() {
        foreach (var name in new[] { "LegacyRuntime.ttf", "Arial.ttf" }) {
            try { var f = Resources.GetBuiltinResource<Font>(name); if (f != null) return f; } catch { }
        }
        return Font.CreateDynamicFontFromOSFont("Arial", 30);
    }

    static void Stretch(RectTransform r, float pad) {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(pad, pad); r.offsetMax = new Vector2(-pad, -pad);
    }

    internal void Toggle() {
        Open = !Open;
        Plugin.Log("[NSGPVR] settings menu " + (Open ? "open" : "closed"));
    }

    void Update() {
        if (VrRig.I == null || VrRig.I.Rig == null) return;
        PollPad();
        const ushort sticks = Pad.LeftThumb | Pad.RightThumb;
        bool combo = (pad & sticks) == sticks && (padPrev & sticks) != sticks;
        if (Input.GetKeyDown(Plugin.C.MenuKey.Value) || (combo && Plugin.C.MenuPadCombo.Value)) Toggle();
        if (canvas == null) Build();
        if (canvas.gameObject.activeSelf != Open) canvas.gameObject.SetActive(Open);
        if (!Open) return;

        if (Pressed(KeyCode.DownArrow, KeyCode.Keypad2, Pad.Down)) Move(1);
        if (Pressed(KeyCode.UpArrow, KeyCode.Keypad8, Pad.Up)) Move(-1);
        if (Pressed(KeyCode.RightArrow, KeyCode.Keypad6, Pad.Right)) items[sel].Change(1);
        if (Pressed(KeyCode.LeftArrow, KeyCode.Keypad4, Pad.Left)) items[sel].Change(-1);
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || PadDown(Pad.A)) items[sel].Activate();
        if (Input.GetKeyDown(KeyCode.Backspace) || PadDown(Pad.X)) items[sel].Reset();
        if (PadDown(Pad.B)) Toggle();
        if (!Input.anyKey && (pad & (Pad.Up | Pad.Down | Pad.Left | Pad.Right)) == 0) repeatAt = 0f;
    }

    // ---- Xbox pad through XInput ----
    static class Pad {
        public const ushort Up = 0x0001, Down = 0x0002, Left = 0x0004, Right = 0x0008,
            LeftThumb = 0x0040, RightThumb = 0x0080, A = 0x1000, B = 0x2000, X = 0x4000;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct XInputState { public uint packet; public ushort buttons; public byte lt, rt; public short lx, ly, rx, ry; }
    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] static extern uint XInputGetState14(uint index, out XInputState state);
    [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")] static extern uint XInputGetState910(uint index, out XInputState state);
    static int xinput;   // 0 untried, 1 xinput1_4, 2 xinput9_1_0, -1 none
    ushort pad, padPrev;
    float nextPadScan;
    readonly bool[] padConnected = new bool[4];

    void PollPad() {
        padPrev = pad;
        pad = 0;
        if (xinput < 0) return;
        // Polling an empty slot is slow; look for newly connected pads only twice a second.
        bool scan = Time.unscaledTime >= nextPadScan;
        if (scan) nextPadScan = Time.unscaledTime + 0.5f;
        for (uint i = 0; i < 4; i++) {
            if (!padConnected[i] && !scan) continue;
            XInputState st;
            uint r;
            try {
                if (xinput == 0 || xinput == 1) { r = XInputGetState14(i, out st); xinput = 1; }
                else r = XInputGetState910(i, out st);
            } catch (DllNotFoundException) {
                if (xinput == 1 || xinput == 0) { xinput = 2; i--; continue; }
                xinput = -1; return;
            } catch (EntryPointNotFoundException) { xinput = -1; return; }
            padConnected[i] = r == 0;
            if (r == 0) pad |= st.buttons;
        }
    }

    bool PadDown(ushort bit) => (pad & bit) != 0 && (padPrev & bit) == 0;

    void LateUpdate() {
        if (!Open || canvas == null || VrRig.I == null) return;
        Layout();
        Render();
    }

    // Key or button down, then auto-repeat while held.
    bool Pressed(KeyCode a, KeyCode b, ushort padBit) {
        if (Input.GetKeyDown(a) || Input.GetKeyDown(b) || PadDown(padBit)) { repeatAt = Time.unscaledTime + 0.4f; return true; }
        bool held = Input.GetKey(a) || Input.GetKey(b) || (pad & padBit) != 0;
        if (held && repeatAt > 0f && Time.unscaledTime >= repeatAt) { repeatAt = Time.unscaledTime + 0.07f; return true; }
        return false;
    }

    void Move(int dir) {
        for (int i = sel + dir; i >= 0 && i < items.Count; i += dir)
            if (items[i].Selectable) { sel = i; return; }
    }

    // Test hook: "menu open|close|select <label>|change <n>|reset".
    internal void Command(string arg) {
        var sp = arg.IndexOf(' ');
        var verb = sp < 0 ? arg : arg.Substring(0, sp);
        var rest = sp < 0 ? "" : arg.Substring(sp + 1);
        switch (verb) {
            case "open": Open = true; break;
            case "close": Open = false; break;
            case "select": { int i = items.FindIndex(it => it.Selectable && it.Label == rest); if (i >= 0) sel = i; break; }
            case "change": items[sel].Change(int.Parse(rest)); break;
            case "activate": items[sel].Activate(); break;
            case "reset": items[sel].Reset(); break;
        }
    }

    void Layout() {
        var rig = VrRig.I;
        var t = (RectTransform)canvas.transform;
        const float width = 0.9f;
        t.localScale = Vector3.one * (width / 900f);
        t.localRotation = Quaternion.identity;
        if (rig.Mode == Mode.Race) {
            float scale = Mathf.Max(0.01f, Plugin.C.WorldScale.Value);
            t.localScale /= scale;
            t.localPosition = new Vector3(0f, -0.05f, 1.0f) / scale;
            t.localRotation = Quaternion.Euler(8f, 0f, 0f);
        } else {
            t.localPosition = new Vector3(0f, Plugin.C.ScreenHeight.Value - 0.1f, Mathf.Min(1.2f, Plugin.C.ScreenDistance.Value * 0.6f));
        }
    }

    void Render() {
        var sb = new StringBuilder();
        sb.Append("<b>NSGPVR settings</b>   <color=#8899aa><size=22>").Append(Plugin.C.MenuKey.Value)
          .Append(" or both sticks: close   Up/Down select   Left/Right change   Enter/A toggle   Backspace/X default   B close</size></color>\n");
        int first = Mathf.Clamp(sel - Rows / 2, 0, Mathf.Max(0, items.Count - Rows));
        for (int i = first; i < Mathf.Min(items.Count, first + Rows); i++) {
            var it = items[i];
            if (!it.Selectable) { sb.Append("<color=#6fa8ff><b>").Append(it.Label).Append("</b></color>\n"); continue; }
            bool s = i == sel;
            sb.Append(s ? "<color=#ffd23f>> " : "   ").Append(it.Label);
            var v = it.Value;
            if (v.Length > 0) sb.Append("   <b>").Append(s ? "< " : "").Append(v).Append(s ? " >" : "").Append("</b>");
            if (s) sb.Append("</color>");
            sb.Append('\n');
        }
        if (first + Rows < items.Count) sb.Append("<color=#8899aa>   ...</color>");
        text.text = sb.ToString();
    }
}
}
