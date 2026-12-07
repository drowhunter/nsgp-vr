using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NsgpVr {
// Floating rear-view mirror above the race HUD panel. A camera above the seat looks straight back; the
// player's own car is hidden from it while it renders, so its bodywork doesn't fill the picture. (A near
// plane just past the chassis tail did that before, but on many car models the rear wing reaches up to
// 0.4 m further back, and it floated in the middle of the mirror.) The picture is shown flipped
// left-right, as a mirror shows it, on a panel in the rig's frame.
[DefaultExecutionOrder(32001)]
internal sealed class RearView : MonoBehaviour {
    internal bool Showing;   // test hook
    const float Aspect = 4f;

    Camera cam;
    RenderTexture rt;
    Canvas panel;
    RawImage image;
    Transform tailCar;
    float tailZ;
    internal static bool ShowOwn;   // test hook: don't hide the player's car
    readonly List<Renderer> own = new List<Renderer>();
    readonly List<Renderer> hidden = new List<Renderer>();
    float ownScanAt;

    void Build() {
        var cgo = new GameObject("NsgpVrRearViewCam");
        DontDestroyOnLoad(cgo);
        cam = cgo.AddComponent<Camera>();
        cam.stereoTargetEye = StereoTargetEyeMask.None;
        cam.depth = -40;
        cam.allowHDR = false;
        cam.enabled = false;
        Camera.onPreCull += HideOwnCar;
        Camera.onPostRender += ShowOwnCar;

        var pgo = new GameObject("NsgpVrRearView", typeof(RectTransform));
        pgo.layer = VrRig.Layer;
        pgo.transform.SetParent(VrRig.I.Rig, false);
        panel = pgo.AddComponent<Canvas>();
        panel.renderMode = RenderMode.WorldSpace;
        panel.sortingOrder = 10;
        var frame = new GameObject("Frame", typeof(RectTransform));
        frame.layer = VrRig.Layer;
        frame.transform.SetParent(pgo.transform, false);
        var fi = frame.AddComponent<Image>();
        fi.color = new Color(0.05f, 0.05f, 0.05f, 1f);
        fi.raycastTarget = false;
        var fr = (RectTransform)frame.transform;
        fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = new Vector2(-12f, -12f); fr.offsetMax = new Vector2(12f, 12f);
        var igo = new GameObject("Picture", typeof(RectTransform));
        igo.layer = VrRig.Layer;
        igo.transform.SetParent(pgo.transform, false);
        image = igo.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.uvRect = new Rect(1f, 0f, -1f, 1f);   // mirror image
        var r = (RectTransform)igo.transform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        pgo.SetActive(false);
    }

    void LateUpdate() {
        var rig = VrRig.I;
        if (rig == null || rig.Rig == null) return;
        if (panel == null) Build();
        Transform car = null;
        if (rig.Mode == Mode.Race && Plugin.C.RearView.Value && rig.PitView == null) {
            var f = GameState.Follow;
            try { car = f != null && f.racingContext.vehicle != null ? f.racingContext.vehicle.transform : null; } catch { car = null; }
        }
        Showing = car != null;
        if (!Showing) { if (panel.gameObject.activeSelf) panel.gameObject.SetActive(false); cam.enabled = false; return; }

        int w = Mathf.Clamp(Plugin.C.RearViewResolution.Value, 128, 2048);
        if (rt == null || rt.width != w) {
            if (rt != null) { cam.targetTexture = null; Destroy(rt); }
            rt = new RenderTexture(w, Mathf.Max(32, Mathf.RoundToInt(w / Aspect)), 24, RenderTextureFormat.ARGB32) { name = "NsgpVrRearViewRT", antiAliasing = 2 };
            cam.targetTexture = rt;
            image.texture = rt;
        }
        if (car != tailCar) { tailCar = car; tailZ = TailZ(car); ownScanAt = 0f; }
        if (Time.unscaledTime >= ownScanAt) { ownScanAt = Time.unscaledTime + 1f; own.Clear(); car.GetComponentsInChildren(false, own); }

        // Camera: above the seat, on the car's centre line, looking straight back.
        var seat = car.InverseTransformPoint(rig.Rig.position);
        var local = new Vector3(0f, seat.y + 0.3f, seat.z);
        var back = Vector3.ProjectOnPlane(-car.forward, Vector3.up);
        if (back.sqrMagnitude < 1e-6f) back = -car.forward;
        back.Normalize();
        var side = Vector3.Cross(Vector3.up, back);
        var dir = Quaternion.AngleAxis(-Plugin.C.RearViewTilt.Value, side) * back;
        cam.transform.SetPositionAndRotation(car.TransformPoint(local), Quaternion.LookRotation(dir, Vector3.up));
        cam.aspect = Aspect;
        float hfov = Mathf.Clamp(Plugin.C.RearViewFov.Value, 20f, 140f) * Mathf.Deg2Rad;
        cam.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(hfov * 0.5f) / Aspect) * Mathf.Rad2Deg;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 1500f;
        var eye = rig.Eye;
        cam.cullingMask = eye.cullingMask & ~(1 << Mirrors.QuadLayer) & ~(1 << VrRig.Layer);
        cam.clearFlags = eye.clearFlags;
        cam.backgroundColor = eye.backgroundColor;
        cam.enabled = true;

        // Panel: centred above the HUD panel, in the rig's frame.
        var c = Plugin.C;
        float scale = Mathf.Max(0.01f, c.WorldScale.Value);
        float hudTop = c.HudHeight.Value + c.HudWidth.Value * Screen.height / Mathf.Max(1f, Screen.width) * 0.5f;
        float width = c.RearViewWidth.Value, height = width / Aspect;
        var t = (RectTransform)panel.transform;
        t.sizeDelta = new Vector2(1000f, 1000f / Aspect);
        t.localScale = Vector3.one * (width / 1000f / scale);
        t.localPosition = new Vector3(0f, hudTop + c.RearViewGap.Value + height * 0.5f, c.HudDistance.Value) / scale;
        t.localRotation = Quaternion.Euler(c.HudTilt.Value, 0f, 0f);
        if (!panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
    }

    void HideOwnCar(Camera c) {
        if (c != cam || ShowOwn) return;
        hidden.Clear();
        foreach (var r in own)
            if (r != null && !r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); }
    }

    void ShowOwnCar(Camera c) {
        if (c != cam) return;
        foreach (var r in hidden) if (r != null) r.forceRenderingOff = false;
        hidden.Clear();
    }

    void OnDestroy() {
        Camera.onPreCull -= HideOwnCar;
        Camera.onPostRender -= ShowOwnCar;
        ShowOwnCar(cam);
    }

    // The rearmost point of the car body (car-local z), from the chassis mesh's own bounds (the
    // renderer's world-space box grows when the car is turned).
    internal float TailZ() => tailZ;
    static float TailZ(Transform car) {
        var chassis = car.Find("Car_chasis");
        var mf = chassis != null ? chassis.GetComponent<MeshFilter>() : null;
        if (mf == null || mf.sharedMesh == null) return -2.5f;
        var b = mf.sharedMesh.bounds;
        var toCar = car.worldToLocalMatrix * chassis.localToWorldMatrix;
        float z = float.MaxValue;
        for (int i = 0; i < 8; i++) {
            var p = new Vector3((i & 1) != 0 ? b.min.x : b.max.x, (i & 2) != 0 ? b.min.y : b.max.y, (i & 4) != 0 ? b.min.z : b.max.z);
            z = Mathf.Min(z, toCar.MultiplyPoint3x4(p).z);
        }
        Plugin.Log($"[NSGPVR] rear view: car tail at z {z:F2}");
        return z;
    }

    // Test hook: the picture as a PNG (as the camera sees it, not flipped).
    internal void Save(string file) {
        if (rt == null) return;
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        RenderTexture.active = prev;
        System.IO.File.WriteAllBytes(file, tex.EncodeToPNG());
        Destroy(tex);
    }
}
}
