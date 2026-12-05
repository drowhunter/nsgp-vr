using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace NsgpVr {
// Race HUD on a floating panel.
// In race view these canvases are switched to Screen Space Camera on a flat capture camera that renders
// them into a transparent texture:
//  - the racing context's Screen Space Overlay canvases (HUDCanvas, Feedback, pit stopwatch),
//  - its pit minigame canvases (Screen Space Camera on the pit camera),
//  - the RaceMenus overlay canvases that pop up during the race (quick start and pit hints).
// Full-screen race menus (results, leaderboards) switch the headset to the virtual screen instead. A second stereo camera draws only the panel layer after the scene, so the cockpit can't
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
    float nextScan, pitShift, pitShiftTarget;

    void Build() {
        var cgo = new GameObject("NsgpVrHudCapture");
        DontDestroyOnLoad(cgo);
        // Away from the track but near the origin, so canvas vertices keep full float precision.
        cgo.transform.position = new Vector3(0f, -2000f, 0f);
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
        if (Time.unscaledTime >= nextScan) { nextScan = Time.unscaledTime + 0.2f; Scan(); }
        Layout();
    }

    void Scan() {
        var f = GameState.Follow;
        if (f == null || f.racingContext == null) return;
        var rc = f.racingContext;
        var pitCam = rc.pitCamera;
        foreach (var cv in rc.GetComponentsInChildren<Canvas>(false)) {
            if (!cv.isRootCanvas) continue;
            if (cv.renderMode == RenderMode.ScreenSpaceOverlay) Redirect(cv);
            else if (cv.renderMode == RenderMode.ScreenSpaceCamera && pitCam != null && cv.worldCamera == pitCam) Redirect(cv);
        }
        var menus = GameState.RaceMenus;
        if (menus != null)
            foreach (var cv in menus.GetComponentsInChildren<Canvas>(false)) {
                if (!cv.isRootCanvas || cv.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                var top = TopUnder(cv.transform, menus.transform);
                if (top == "PauseMenu" || GameState.IsScreenMenu(top)) continue;
                Redirect(cv);
            }
        int mask = 0;
        foreach (var s in redirected) if (s.canvas != null) mask |= 1 << s.canvas.gameObject.layer;
        capture.cullingMask = mask;
        pitShiftTarget = VrRig.I.PitView != null ? PitContentShift(pitCam) : 0f;
    }

    void Redirect(Canvas cv) {
        redirected.Add(new Saved { canvas = cv, mode = cv.renderMode, cam = cv.worldCamera, plane = cv.planeDistance });
        cv.renderMode = RenderMode.ScreenSpaceCamera;
        cv.worldCamera = capture;
        cv.planeDistance = 1f;
        Plugin.Log($"[NSGPVR] HUD canvas redirected: {cv.transform.parent?.name}/{cv.name} (layer {cv.gameObject.layer})");
    }

    static string TopUnder(Transform t, Transform root) {
        while (t.parent != null && t.parent != root) t = t.parent;
        return t.name;
    }

    // The flat game puts the pit minigame to one side of the car. In the cockpit it should be ahead:
    // returns how far (fraction of the panel width) to slide the panel so the pit UI is centred.
    float PitContentShift(Camera pitCam) {
        float minX = 1f, maxX = 0f;
        var corners = new Vector3[4];
        foreach (var s in redirected) {
            if (s.canvas == null || s.cam != pitCam || !s.canvas.isActiveAndEnabled) continue;
            var canvasRt = (RectTransform)s.canvas.transform;
            float canvasW = canvasRt.rect.width;
            foreach (var g in s.canvas.GetComponentsInChildren<Graphic>(false)) {
                if (!g.enabled || g.color.a < 0.05f || g.canvasRenderer.GetInheritedAlpha() < 0.05f) continue;
                var r = g.rectTransform;
                if (r.rect.width * r.lossyScale.x > 0.8f * canvasW * canvasRt.lossyScale.x) continue;   // full-screen backdrops
                r.GetWorldCorners(corners);
                foreach (var c in corners) {
                    float x = capture.WorldToViewportPoint(c).x;
                    minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                }
            }
        }
        if (maxX <= minX) return 0f;
        return 0.5f - Mathf.Clamp01((minX + maxX) * 0.5f);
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
        pitShift = pitShiftTarget = 0f;
    }

    // Panel in the rig's frame (follows the car's heading, not the head), sized in metres.
    void Layout() {
        var c = Plugin.C;
        float scale = Mathf.Max(0.01f, Plugin.C.WorldScale.Value);
        float aspect = rt != null ? (float)rt.height / rt.width : 9f / 16f;
        var t = (RectTransform)panel.transform;
        t.sizeDelta = new Vector2(1000f, 1000f * aspect);
        t.localScale = Vector3.one * (c.HudWidth.Value / 1000f / scale);
        pitShift = Mathf.MoveTowards(pitShift, pitShiftTarget, Time.unscaledDeltaTime * 2f);
        t.localPosition = new Vector3(pitShift * c.HudWidth.Value, c.HudHeight.Value, c.HudDistance.Value) / scale;
        t.localRotation = Quaternion.Euler(c.HudTilt.Value, 0f, 0f);
    }
}
}
