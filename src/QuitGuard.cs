using HarmonyLib;
using Rewired;
using UnityEngine;
using UnityEngine.UI;

namespace NsgpVr {
// On the title screen, Back (B, Escape) runs the game's Quit to desktop at once, with no warning.
// Make Back ask first: the first press shows "Press B again to quit" on the virtual screen and only a
// second Back within a few seconds quits. A Quit chosen in a menu (with A or a click) is not touched.
[HarmonyPatch(typeof(QuitToDesktop), nameof(QuitToDesktop.Quit))]
static class QuitGuard {
    const float Window = 3f;
    static float armedUntil = -1f;
    internal static bool Armed => Time.unscaledTime < armedUntil;

    static bool Prefix() {
        if (!Plugin.C.ConfirmQuit.Value || !BackPressed()) return true;
        if (Armed) { armedUntil = -1f; Plugin.Log("[NSGPVR] quit confirmed with a second Back"); return true; }
        armedUntil = Time.unscaledTime + Window;
        ScreenToast.Show("Press B again to quit to desktop", Window);
        Plugin.Log("[NSGPVR] Back on the title screen: quit needs a second press");
        return false;
    }

    static bool BackPressed() {
        if (Input.GetKey(KeyCode.Escape) || Input.GetKeyUp(KeyCode.Escape)) return true;
        if (!ReInput.isReady) return false;
        var p = ReInput.players.GetPlayer(0);
        return p != null && (p.GetButton("UIBack") || p.GetButtonDown("UIBack") || p.GetButtonUp("UIBack"));
    }
}

// A short message across the bottom of the virtual screen (and the desktop window's copy in the headset).
internal sealed class ScreenToast : MonoBehaviour {
    static ScreenToast inst;
    Text text;
    Image bg;
    float until;

    internal static void Create(RectTransform screen) {
        var go = new GameObject("NsgpVrToast", typeof(RectTransform));
        go.layer = screen.gameObject.layer;
        go.transform.SetParent(screen, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = new Vector2(0.2f, 0.42f); r.anchorMax = new Vector2(0.8f, 0.58f);
        r.offsetMin = r.offsetMax = Vector2.zero;
        inst = go.AddComponent<ScreenToast>();
        inst.bg = go.AddComponent<Image>();
        inst.bg.color = new Color(0.03f, 0.04f, 0.07f, 0.9f);
        inst.bg.raycastTarget = false;
        var tg = new GameObject("Text", typeof(RectTransform));
        tg.layer = go.layer;
        tg.transform.SetParent(go.transform, false);
        var tr = (RectTransform)tg.transform;
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
        inst.text = tg.AddComponent<Text>();
        inst.text.font = Menu.LoadFont();
        inst.text.fontSize = 34;
        inst.text.fontStyle = FontStyle.Bold;
        inst.text.alignment = TextAnchor.MiddleCenter;
        inst.text.color = new Color(1f, 0.82f, 0.25f);
        inst.text.raycastTarget = false;
        inst.Hide();
    }

    internal static bool Showing => inst != null && inst.bg.enabled;

    internal static void Show(string msg, float seconds) {
        if (inst == null) return;
        inst.text.text = msg;
        inst.until = Time.unscaledTime + seconds;
        inst.bg.enabled = inst.text.enabled = true;
        inst.transform.SetAsLastSibling();
    }

    void Hide() { bg.enabled = text.enabled = false; }

    void Update() { if (bg.enabled && Time.unscaledTime >= until) Hide(); }
}
}
