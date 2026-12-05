using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace NsgpVr {
// Race HUD on a floating panel.
// In race view the racing context's Screen Space Overlay canvases (HUDCanvas, Feedback, pit stopwatch)
// are switched to Screen Space Camera on a flat capture camera that renders them into a transparent
// texture. A second stereo camera draws only the panel layer after the scene, so the cockpit can't
// hide the panel. Everything is restored when the race view ends.
internal sealed class HudPanel : MonoBehaviour {
    internal bool Visible;
    internal int Redirected => redirected.Count;

    struct Saved { public Canvas canvas; public RenderMode mode; public Camera cam; public float plane; }
    readonly List<Saved> redirected = new List<Saved>();
    Camera capture, overlayEye;
    RenderTexture rt;
    Canvas panel;
    RawImage image;
    float nextScan;

    void Build() {
        var cgo = new GameObject("NsgpVrHudCapture");
        DontDestroyOnLoad(cgo);
        cgo.transform.position = new Vector3(0f, 30000f, 0f);
        capture = cgo.AddComponent<Camera>();
        capture.stereoTargetEye = StereoTargetEyeMask.None;
        capture.clearFlags = CameraClearFlags.SolidColor;
        capture.backgroundColor = new Color(0f, 0f, 0f, 0f);
        capture.allowHDR = false; capture.allowMSAA = false;
        capture.nearClipPlane = 0.1f; capture.farClipPlane = 10f;
        capture.depth = -50;
        capture.cullingMask = 0;
        capture.enabled = false;

        var rig = VrRig.I;
        overlayEye = new GameObject("NsgpVrHudEye").AddComponent<Camera>();
        overlayEye.transform.SetParent(rig.Eye.transform, false);
        overlayEye.stereoTargetEye = StereoTargetEyeMask.Both;
        overlayEye.clearFlags = CameraClearFlags.Depth;
        overlayEye.cullingMask = 1 << VrRig.Layer;
        overlayEye.depth = rig.Eye.depth + 1;
        overlayEye.nearClipPlane = 0.02f; overlayEye.farClipPlane = 50f;
        overlayEye.enabled = false;
        XRDevice.DisableAutoXRCameraTracking(overlayEye, true);

        var pgo = new GameObject("NsgpVrHudPanel", typeof(RectTransform));
        pgo.layer = VrRig.Layer;
        pgo.transform.SetParent(rig.Rig, false);
        panel = pgo.AddComponent<Canvas>();
        panel.renderMode = RenderMode.WorldSpace;
        var igo = new GameObject("Image", typeof(RectTransform));
        igo.layer = VrRig.Layer;
        igo.transform.SetParent(pgo.transform, false);
        image = igo.AddComponent<RawImage>();
        image.raycastTarget = false;
        var r = (RectTransform)igo.transform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        pgo.SetActive(false);
    }

    internal void OnMode(Mode m) {
        if (capture == null) Build();
        bool on = m == Mode.Race && Plugin.C.HudPanel.Value;
        if (!on) { Restore(); Visible = false; capture.enabled = false; overlayEye.enabled = false; panel.gameObject.SetActive(false); return; }
        Visible = true;
        nextScan = 0f;
        capture.enabled = true;
        overlayEye.enabled = true;
        panel.gameObject.SetActive(true);
    }

    void LateUpdate() {
        if (!Visible) return;
        if (rt == null || rt.width != Screen.width || rt.height != Screen.height) {
            if (rt != null) { capture.targetTexture = null; Destroy(rt); }
            rt = new RenderTexture(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32) { name = "NsgpVrHudRT" };
            capture.targetTexture = rt;
            image.texture = rt;
        }
        if (Time.unscaledTime >= nextScan) { nextScan = Time.unscaledTime + 0.5f; Scan(); }
        Layout();
    }

    // Redirect every active overlay canvas of the player's racing context.
    void Scan() {
        var f = GameState.Follow;
        if (f == null || f.racingContext == null) return;
        int mask = 0;
        foreach (var cv in f.racingContext.GetComponentsInChildren<Canvas>(false)) {
            if (!cv.isRootCanvas || cv.renderMode != RenderMode.ScreenSpaceOverlay) continue;
            redirected.Add(new Saved { canvas = cv, mode = cv.renderMode, cam = cv.worldCamera, plane = cv.planeDistance });
            cv.renderMode = RenderMode.ScreenSpaceCamera;
            cv.worldCamera = capture;
            cv.planeDistance = 1f;
            Plugin.Log($"[NSGPVR] HUD canvas redirected: {cv.name} (layer {cv.gameObject.layer})");
        }
        foreach (var s in redirected) if (s.canvas != null) mask |= 1 << s.canvas.gameObject.layer;
        capture.cullingMask = mask;
    }

    void Restore() {
        foreach (var s in redirected) {
            if (s.canvas == null) continue;
            s.canvas.renderMode = s.mode;
            s.canvas.worldCamera = s.cam;
            s.canvas.planeDistance = s.plane;
        }
        if (redirected.Count > 0) Plugin.Log($"[NSGPVR] HUD canvases restored: {redirected.Count}");
        redirected.Clear();
    }

    // Panel in the rig's frame (follows the car's heading, not the head), sized in metres.
    void Layout() {
        var c = Plugin.C;
        float scale = Mathf.Max(0.01f, Plugin.C.WorldScale.Value);
        float aspect = rt != null ? (float)rt.height / rt.width : 9f / 16f;
        var t = (RectTransform)panel.transform;
        t.sizeDelta = new Vector2(1000f, 1000f * aspect);
        t.localScale = Vector3.one * (c.HudWidth.Value / 1000f / scale);
        t.localPosition = new Vector3(0f, c.HudHeight.Value, c.HudDistance.Value) / scale;
        t.localRotation = Quaternion.Euler(c.HudTilt.Value, 0f, 0f);
    }
}
}
