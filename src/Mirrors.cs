using System.Collections.Generic;
using UnityEngine;

namespace NsgpVr {
// Working side mirrors in the race view. The player car's chassis mesh has a mirror housing beside the
// cockpit on each side, whose grey back face is the glass. Each mirror gets a camera at the head's
// reflection in the glass plane, with an off-axis frustum through the glass, rendering into a small
// texture shown on a quad over the glass. The quads are on their own layer, which only the VR eye draws.
[DefaultExecutionOrder(32001)]
internal sealed class Mirrors : MonoBehaviour {
    internal const int QuadLayer = 3;   // unnamed and unused by the game
    internal int Active;                // mirrors rendering this frame (test hook)

    internal sealed class Glass {
        public Vector3 center, normal, right, up;   // car-local; normal points back at the driver
        public float width, height;
        public Camera cam;
        public RenderTexture rt;
        public GameObject quad;
        public Material mat;
    }

    Mesh analysed;
    Transform carRoot;
    readonly List<Glass> glasses = new List<Glass>();

    void LateUpdate() {
        var rig = VrRig.I;
        Active = 0;
        Vehicle car = null;
        if (rig != null && rig.Mode == Mode.Race && Plugin.C.Mirrors.Value) {
            var f = GameState.Follow;
            try { car = f != null && f.racingContext != null ? f.racingContext.vehicle : null; } catch { car = null; }
        }
        if (car == null) { Show(false); return; }
        var chassis = car.transform.Find("Car_chasis");
        var mf = chassis != null ? chassis.GetComponent<MeshFilter>() : null;
        var mesh = mf != null ? mf.sharedMesh : null;
        // Only from the cockpit: a chase camera is too far away to see the mirrors.
        var head = rig.Eye.transform.position;
        var headLocal = car.transform.InverseTransformPoint(head);
        if (headLocal.sqrMagnitude > 2.5f * 2.5f) { Show(false); return; }
        // The glasses are looked for from the head's place in the cockpit (centred), once per car model.
        if (mesh != analysed || car.transform != carRoot) {
            Clear(); analysed = mesh; carRoot = car.transform;
            if (mesh != null) Find(mesh, chassis, carRoot, new Vector3(0f, headLocal.y, headLocal.z));
        }
        if (glasses.Count == 0) { Show(false); return; }
        // Resolution changed (settings menu): rebuild the pictures.
        if (glasses[0].rt != null && glasses[0].rt.width != Mathf.Clamp(Plugin.C.MirrorResolution.Value, 64, 2048)) { Clear(); analysed = null; return; }
        var src = rig.Eye;
        foreach (var g in glasses) {
            if (g.quad == null) Build(g);
            if (!g.quad.activeSelf) g.quad.SetActive(true);
            if (Place(g, head, src)) { g.cam.enabled = true; Active++; } else g.cam.enabled = false;
        }
    }

    // Camera at the head's mirror image behind the glass, looking along the reflected ray through the
    // glass centre, turned outward and with a wider field of view than a flat mirror (a flat glass this
    // small mostly shows the car's own sidepod). The near plane sits at the glass so the housing doesn't
    // block the view.
    bool Place(Glass g, Vector3 head, Camera eye) {
        var t = carRoot;
        var n = t.TransformDirection(ViewNormal(g.normal));
        var p = t.TransformPoint(g.center);
        float dist = Vector3.Dot(head - p, n);
        if (dist < 0.02f) return false;   // behind the glass
        var e = head - 2f * dist * n;
        var vu = t.up;
        var ray = p - e;
        float along = ray.magnitude;
        // The glass sits below eye level, so the reflected ray points at the road: level it with the car
        // (plus the tilt setting), then turn it outward, towards the car's outside (car-local -x for the
        // left mirror).
        var flat = Vector3.ProjectOnPlane(ray, vu);
        if (flat.sqrMagnitude < 1e-6f) flat = ray;
        flat.Normalize();
        var side = Vector3.Cross(vu, flat);
        float outward = Mathf.Clamp(Plugin.C.MirrorOutward.Value, -30f, 60f) * (g.center.x < 0f ? 1f : -1f);
        var dir = Quaternion.AngleAxis(outward, vu) * Quaternion.AngleAxis(-Mathf.Clamp(Plugin.C.MirrorTilt.Value, -30f, 30f), side) * flat;
        var cam = g.cam;
        cam.transform.SetPositionAndRotation(e, Quaternion.LookRotation(dir, vu));
        cam.ResetProjectionMatrix();
        cam.aspect = g.width / g.height;
        float hfov = Mathf.Clamp(Plugin.C.MirrorFov.Value, 10f, 120f) * Mathf.Deg2Rad;
        cam.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(hfov * 0.5f) / cam.aspect) * Mathf.Rad2Deg;
        cam.nearClipPlane = Mathf.Max(0.01f, along - 0.03f);
        cam.farClipPlane = 1500f;
        cam.cullingMask = eye.cullingMask & ~(1 << QuadLayer) & ~(1 << VrRig.Layer);
        cam.clearFlags = eye.clearFlags;
        cam.backgroundColor = eye.backgroundColor;
        return true;
    }

    // The direction the mirror is aimed from. Glass angled in towards the driver by more than the
    // 1980s cars' 13 degrees (some 2000s, 2010s and 2020s cars, up to 29) faces the head so squarely that a
    // true reflection shows mostly the car itself: aim it as if it were angled 13 degrees, so the Outward
    // setting means the same on every car.
    const float MaxInwardYaw = 13f;
    static Vector3 ViewNormal(Vector3 n) {
        float yaw = Mathf.Atan2(n.x, -n.z) * Mathf.Rad2Deg;
        if (Mathf.Abs(yaw) <= MaxInwardYaw) return n;
        return Quaternion.AngleAxis(yaw - Mathf.Sign(yaw) * MaxInwardYaw, Vector3.up) * n;
    }

    void Build(Glass g) {
        int w = Mathf.Clamp(Plugin.C.MirrorResolution.Value, 64, 2048);
        int h = Mathf.Max(16, Mathf.RoundToInt(w * g.height / g.width));
        g.rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "NsgpVrMirrorRT", antiAliasing = 2 };
        var cgo = new GameObject("NsgpVrMirrorCam");
        DontDestroyOnLoad(cgo);
        g.cam = cgo.AddComponent<Camera>();
        g.cam.stereoTargetEye = StereoTargetEyeMask.None;
        g.cam.targetTexture = g.rt;
        g.cam.depth = -40;
        g.cam.allowHDR = false;

        // Quad over the glass, a few millimetres towards the driver, in car-local space.
        g.quad = new GameObject("NsgpVrMirror", typeof(MeshFilter), typeof(MeshRenderer));
        g.quad.layer = QuadLayer;
        g.quad.transform.SetParent(carRoot, false);
        var c = g.center + g.normal * 0.003f;
        var pa = c - g.right * (g.width * 0.5f) - g.up * (g.height * 0.5f);
        var m = new Mesh { name = "NsgpVrMirrorQuad" };
        m.vertices = new[] { pa, pa + g.right * g.width, pa + g.up * g.height, pa + g.right * g.width + g.up * g.height };
        m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        m.triangles = new[] { 0, 1, 2, 2, 1, 3, 0, 2, 1, 2, 3, 1 };   // both sides
        m.RecalculateBounds();
        g.quad.GetComponent<MeshFilter>().sharedMesh = m;
        g.mat = new Material(Shader.Find("Unlit/Texture")) { mainTexture = g.rt };
        var mr = g.quad.GetComponent<MeshRenderer>();
        mr.sharedMaterial = g.mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    // Test hook: each mirror's picture as <prefix>_<n>.png (left mirror first).
    internal void Save(string prefix) {
        int i = 0;
        foreach (var g in glasses) {
            if (g.rt == null) continue;
            var prev = RenderTexture.active;
            RenderTexture.active = g.rt;
            var tex = new Texture2D(g.rt.width, g.rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, g.rt.width, g.rt.height), 0, 0);
            RenderTexture.active = prev;
            System.IO.File.WriteAllBytes($"{prefix}_{i++}.png", tex.EncodeToPNG());
            Destroy(tex);
        }
    }

    void Show(bool on) {
        foreach (var g in glasses) {
            if (g.quad != null && g.quad.activeSelf != on) g.quad.SetActive(on);
            if (g.cam != null && !on) g.cam.enabled = false;
        }
    }

    void Clear() {
        foreach (var g in glasses) {
            if (g.quad != null) Destroy(g.quad);
            if (g.cam != null) Destroy(g.cam.gameObject);
            if (g.rt != null) Destroy(g.rt);
            if (g.mat != null) Destroy(g.mat);
        }
        glasses.Clear();
    }

    void Find(Mesh mesh, Transform chassis, Transform car, Vector3 head) {
        if (!mesh.isReadable) { Plugin.Log("[NSGPVR] mirrors: chassis mesh not readable"); return; }
        string why;
        var found = Detect(mesh, car.worldToLocalMatrix * chassis.localToWorldMatrix, head, out why);
        if (found == null) { Plugin.Log($"[NSGPVR] mirrors: none found on {mesh.name} ({why})"); return; }
        glasses.AddRange(found);
        foreach (var g in found) Plugin.Log($"[NSGPVR] mirror on {mesh.name}: centre {g.center:F3} normal {g.normal:F2} size {g.width:F3} x {g.height:F3}");
    }

    // Find the two mirror glasses: small flat faces, wider than tall, beside the cockpit and above its
    // floor, turned back towards the driver's head (straight back, or angled in, as on some 2000s cars),
    // one on each side and symmetric. Any other car shape gets no mirrors rather than wrong ones. head is car-local.
    internal static Glass[] Detect(Mesh mesh, Matrix4x4 toCar, Vector3 head, out string why, bool legacy = false) {
        var verts = mesh.vertices;
        for (int i = 0; i < verts.Length; i++) verts[i] = toCar.MultiplyPoint3x4(verts[i]);
        var tris = mesh.triangles;
        var bySide = new[] { new List<int>(), new List<int>() };
        for (int i = 0; i < tris.Length; i += 3) {
            Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
            var cr = Vector3.Cross(b - a, c - a);
            if (cr.sqrMagnitude < 1e-12f) continue;
            var n = cr.normalized;
            var m = (a + b + c) / 3f;
            if (legacy) { if (n.z > -0.95f) continue; }
            else {
                if (n.z > -0.5f) continue;   // faces the back of the car
                if (Vector3.Dot(n, (head - m).normalized) < 0.8f) continue;   // within ~37 degrees of the head
            }
            float ax = Mathf.Abs(m.x);
            if (ax < 0.2f || ax > 1.2f || m.y < (legacy ? -0.1f : 0.08f) || m.y > 0.8f || m.z < -1.2f || m.z > (legacy ? 1.2f : 1.5f)) continue;
            bySide[m.x < 0 ? 0 : 1].Add(i);
        }
        var found = new Glass[2];
        for (int s = 0; s < 2; s++) found[s] = Best(bySide[s], verts, tris, legacy);
        if (found[0] == null || found[1] == null) { why = found[0] == null && found[1] == null ? "no glass" : "only one side"; return null; }
        if (Mathf.Abs(found[0].center.x + found[1].center.x) > 0.1f || Mathf.Abs(found[0].center.y - found[1].center.y) > 0.05f
            || Mathf.Abs(found[0].center.z - found[1].center.z) > 0.05f) { why = $"not symmetric: {found[0].center:F3} {found[1].center:F3}"; return null; }
        why = null;
        return found;
    }

    // The largest group of coplanar, touching triangles that is mirror-sized.
    static Glass Best(List<int> cand, Vector3[] v, int[] tris, bool legacy) {
        Glass best = null; float bestArea = 0f;
        var used = new bool[cand.Count];
        for (int k = 0; k < cand.Count; k++) {
            if (used[k]) continue;
            var group = new List<int> { cand[k] }; used[k] = true;
            var n0 = Vector3.Cross(v[tris[cand[k] + 1]] - v[tris[cand[k]]], v[tris[cand[k] + 2]] - v[tris[cand[k]]]).normalized;
            float d0 = Vector3.Dot(n0, v[tris[cand[k]]]);
            for (int grew = 1; grew > 0;) {
                grew = 0;
                for (int j = 0; j < cand.Count; j++) {
                    if (used[j]) continue;
                    int t = cand[j];
                    var nj = Vector3.Cross(v[tris[t + 1]] - v[tris[t]], v[tris[t + 2]] - v[tris[t]]).normalized;
                    if (Vector3.Dot(nj, n0) < 0.99f || Mathf.Abs(Vector3.Dot(n0, v[tris[t]]) - d0) > 0.01f) continue;
                    if (!Touches(t, group, v, tris)) continue;
                    group.Add(t); used[j] = true; grew++;
                }
            }
            float area = 0f; var nsum = Vector3.zero;
            foreach (var t in group) { var cr = Vector3.Cross(v[tris[t + 1]] - v[tris[t]], v[tris[t + 2]] - v[tris[t]]); area += cr.magnitude * 0.5f; nsum += cr; }
            if (area < 0.003f || area > 0.1f || area <= bestArea) continue;
            var n = nsum.normalized;
            var up = Vector3.ProjectOnPlane(Vector3.up, n).normalized;
            var right = Vector3.Cross(up, n);   // the mirror camera's right (it looks along n, through the glass)
            float minR = float.MaxValue, maxR = float.MinValue, minU = float.MaxValue, maxU = float.MinValue;
            var origin = v[tris[group[0]]];
            foreach (var t in group)
                for (int q = 0; q < 3; q++) {
                    var d = v[tris[t + q]] - origin;
                    float r = Vector3.Dot(d, right), u = Vector3.Dot(d, up);
                    minR = Mathf.Min(minR, r); maxR = Mathf.Max(maxR, r); minU = Mathf.Min(minU, u); maxU = Mathf.Max(maxU, u);
                }
            float w = maxR - minR, h = maxU - minU;
            // Mirror glass is wider than tall (the faces it used to be confused with on some 2000s cars,
            // low down at the back of the cockpit sides, are not).
            if (w < 0.04f || h < 0.02f || w / h > 6f || (legacy ? h / w > 3f : w < h * 1.2f)) continue;
            var center = origin + right * ((minR + maxR) * 0.5f) + up * ((minU + maxU) * 0.5f);
            bestArea = area;
            best = new Glass { normal = n, up = up, right = right, width = w, height = h, center = center };
        }
        return best;
    }

    static bool Touches(int t, List<int> group, Vector3[] v, int[] tris) {
        foreach (var g in group)
            for (int a = 0; a < 3; a++)
                for (int b = 0; b < 3; b++)
                    if ((v[tris[t + a]] - v[tris[g + b]]).sqrMagnitude < 1e-6f) return true;
        return false;
    }
}
}
