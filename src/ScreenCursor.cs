using UnityEngine;
using UnityEngine.UI;

namespace NsgpVr {
// The mouse cursor on the virtual screen. The game hides the Windows cursor and draws its own pointer
// (a Rewired PlayerMouse, MouseClickPosition), but only in mouse/keyboard mode (MouseControllerHide).
// With a pad or wheel as player 1 the mouse moves that pointer unseen (moving the mouse no longer
// switches to keyboard mode, see PadPrompts). Draw an arrow at the game's pointer position then, for a
// few seconds after the mouse moves; a click switches the game to its own pointer and this one hides.
internal sealed class ScreenCursor : MonoBehaviour {
    const float Height = 22f;      // in screen canvas units (the screen is 1000 wide)
    const float IdleHide = 5f;     // seconds without movement before hiding in pad mode

    internal static bool Showing;
    internal static string Why = "";
    RectTransform rt, area;
    RawImage img;
    Vector3 lastMouse;
    float movedAt = -100f;

    internal static ScreenCursor Create(RectTransform screen) {
        var go = new GameObject("NsgpVrCursor", typeof(RectTransform));
        go.layer = screen.gameObject.layer;
        go.transform.SetParent(screen, false);
        var c = go.AddComponent<ScreenCursor>();
        c.area = screen;
        c.rt = (RectTransform)go.transform;
        c.rt.anchorMin = c.rt.anchorMax = new Vector2(0f, 0f);
        c.rt.pivot = new Vector2(0f, 1f);   // the arrow's tip
        var tex = Arrow();
        c.rt.sizeDelta = new Vector2(Height * tex.width / tex.height, Height);
        c.img = go.AddComponent<RawImage>();
        c.img.texture = tex;
        c.img.raycastTarget = false;
        return c;
    }

    void LateUpdate() {
        var m = Input.mousePosition;
        if (m != lastMouse || Input.GetMouseButton(0) || Input.GetMouseButton(1)) { lastMouse = m; movedAt = Time.unscaledTime; }
        bool inside = m.x >= 0f && m.y >= 0f && m.x <= Screen.width && m.y <= Screen.height;
        bool recent = Time.unscaledTime - movedAt < IdleHide;
        // NsgpWheel's setup panel hides the game's pointer and reads the real mouse, so follow that.
        bool wheelSetup = PadPrompts.WheelSetupOpen;
        bool gameShowsPointer = TWK.MouseControllerHide == 0 && !wheelSetup;
        var pos = wheelSetup ? (Vector2)m : PointerPosition(m);
        bool show = Plugin.C.ScreenCursor.Value && inside && (recent || wheelSetup) && !gameShowsPointer && Cursor.lockState != CursorLockMode.Locked;
        Showing = show && isActiveAndEnabled;
        Why = $"mouse {m.x:F0},{m.y:F0} pointer {pos.x:F0},{pos.y:F0} in={inside} recent={recent} gamePointer={gameShowsPointer}";
        if (img.enabled != show) img.enabled = show;
        if (!show) return;
        var size = area.rect.size;
        rt.anchoredPosition = new Vector2(pos.x / Screen.width * size.x, pos.y / Screen.height * size.y);
        rt.SetAsLastSibling();
    }

    // Where the game's own pointer is (what a click hits); the mouse position if there is none.
    static readonly System.Reflection.FieldInfo InstField = HarmonyLib.AccessTools.Field(typeof(MouseClickPosition), "inst");
    static readonly System.Reflection.FieldInfo PlayerMouseField = HarmonyLib.AccessTools.Field(typeof(MouseClickPosition), "playerMouse");
    static Vector2 PointerPosition(Vector3 mouse) {
        try {
            var inst = InstField?.GetValue(null);
            if (inst is Object o && o != null && PlayerMouseField?.GetValue(inst) is Rewired.Components.PlayerMouse pm && pm.isActiveAndEnabled)
                return pm.screenPosition;
        } catch { }
        return mouse;
    }

    // A classic arrow pointer, white with a black outline, drawn at 4x and box-filtered.
    static Texture2D Arrow() {
        // Outline in pointer pixels, y down, tip at (0,0).
        var poly = new[] {
            new Vector2(0f, 0f), new Vector2(0f, 17f), new Vector2(4f, 13.2f), new Vector2(7.2f, 20f),
            new Vector2(9.6f, 19f), new Vector2(6.6f, 12.4f), new Vector2(12f, 12.4f)
        };
        const int W = 16, H = 24, S = 4;
        const float outline = 1.1f;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "NsgpVrCursor" };
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++) {
                float a = 0f, white = 0f;
                for (int sy = 0; sy < S; sy++)
                    for (int sx = 0; sx < S; sx++) {
                        var p = new Vector2(x + (sx + 0.5f) / S - 0.5f, y + (sy + 0.5f) / S - 0.5f);
                        bool inPoly = Inside(poly, p);
                        float d = EdgeDistance(poly, p);
                        if (inPoly && d > outline) { a++; white++; }
                        else if (inPoly || d <= outline) a++;
                    }
                a /= S * S; white /= S * S;
                float lum = a > 0f ? white / a : 0f;
                px[(H - 1 - y) * W + x] = new Color(lum, lum, lum, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static bool Inside(Vector2[] poly, Vector2 p) {
        bool c = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) c = !c;
        return c;
    }

    static float EdgeDistance(Vector2[] poly, Vector2 p) {
        float best = float.MaxValue;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++) {
            Vector2 a = poly[j], b = poly[i], ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
        }
        return best;
    }
}
}
