using System.IO;
using System.Text;
using BepInEx;
using UnityEngine;
using UnityEngine.XR;

namespace NsgpVr {
internal static class Diag {
    internal static bool FirstRaceDump = true;

    static string PathOf(Transform t) {
        var sb = new StringBuilder(t.name);
        for (var p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/");
        return sb.ToString();
    }

    static string Mask(int m) {
        if (m == -1) return "Everything";
        var sb = new StringBuilder();
        for (int i = 0; i < 32; i++) if ((m & (1 << i)) != 0) sb.Append(sb.Length > 0 ? "," : "").Append(LayerMask.LayerToName(i) is var n && n.Length > 0 ? n : i.ToString());
        return sb.ToString();
    }

    public static void Dump(string why) {
        var sb = new StringBuilder();
        sb.AppendLine($"[NSGPVR] ===== dump ({why}) CameraState={GameState.CameraState} RaceState={GameState.RaceState} paused={GameState.RacePaused} screen={Screen.width}x{Screen.height}");
        foreach (var c in Object.FindObjectsOfType<Camera>(true)) {
            var tt = c.targetTexture;
            sb.AppendLine($"  CAM {PathOf(c.transform)} en={c.enabled}/{c.gameObject.activeInHierarchy} depth={c.depth} clear={c.clearFlags} mask={Mask(c.cullingMask)} rect={c.rect} px={c.pixelWidth}x{c.pixelHeight} " +
                $"rt={(tt ? tt.width + "x" + tt.height : "-")} eye={c.stereoTargetEye} fov={c.fieldOfView:F1} near={c.nearClipPlane} far={c.farClipPlane} layer={c.gameObject.layer} tag={c.tag}");
        }
        foreach (var cv in Object.FindObjectsOfType<Canvas>(true)) {
            if (!cv.isRootCanvas) continue;
            sb.AppendLine($"  CANVAS {PathOf(cv.transform)} active={cv.gameObject.activeInHierarchy} mode={cv.renderMode} cam={(cv.worldCamera ? cv.worldCamera.name : "-")} " +
                $"plane={cv.planeDistance} order={cv.sortingOrder} layer={cv.gameObject.layer}");
        }
        foreach (var u in Object.FindObjectsOfType<UICamera>(true))
            sb.AppendLine($"  UICAMERA {PathOf(u.transform)} src={(u.myCamera ? u.myCamera.name : "-")} via={(u.Via() ? u.Via().name : "-")} frac={u.forceFraction}");
        foreach (var s in Object.FindObjectsOfType<SyncCamera>(true))
            sb.AppendLine($"  SYNC {PathOf(s.transform)} from={(s.from ? s.from.name : "-")} to={(s.to ? s.to.name : "-")}");
        var f = FollowCam.inst;
        if (f != null) sb.AppendLine($"  FOLLOW {PathOf(f.transform)} enabled={f.isActiveAndEnabled} cam={(f.Cam() ? f.Cam().name : "-")} fixed={f.updateFixed} config={GameState.FollowConfig} pos={f.transform.position}");
        for (int i = 0; i < 32; i++) { var n = LayerMask.LayerToName(i); if (n.Length > 0) sb.Append($" L{i}={n}"); }
        Plugin.Log(sb.ToString());
    }

    // Hierarchy under every object whose path ends with `path`: active state, layer, renderers, cameras, canvases, animators.
    public static void Tree(string path, int depth) {
        var sb = new StringBuilder($"[NSGPVR] ===== tree {path} depth {depth}\n");
        int found = 0;
        foreach (var t in Resources.FindObjectsOfTypeAll<Transform>()) {
            if (!t.gameObject.scene.IsValid()) continue;
            if (!PathOf(t).EndsWith(path)) continue;
            found++;
            TreeNode(sb, t, 0, depth);
        }
        if (found == 0) sb.AppendLine("  (not found)");
        Plugin.Log(sb.ToString());
    }

    static void TreeNode(StringBuilder sb, Transform t, int level, int depth) {
        sb.Append(' ', 2 + level * 2).Append(level == 0 ? PathOf(t) : t.name)
          .Append($" [{(t.gameObject.activeSelf ? "on" : "off")}{(t.gameObject.activeInHierarchy ? "" : ",hidden")} L{t.gameObject.layer}] pos={t.position:F2} s={t.lossyScale:F2}");
        foreach (var c in t.GetComponents<Component>()) {
            if (c == null || c is Transform) continue;
            sb.Append(' ').Append(c.GetType().Name);
            if (c is Renderer r) {
                var m = r.sharedMaterial;
                sb.Append($"(en={r.enabled} b={r.bounds.center:F1}/{r.bounds.size:F1} mat={(m ? m.name : "-")} sh={(m && m.shader ? m.shader.name : "-")}{(m && m.HasProperty("_Color") ? " col=" + m.color : "")})");
            } else if (c is Camera cam) sb.Append($"(en={cam.enabled} clear={cam.clearFlags} bg={cam.backgroundColor} mask={Mask(cam.cullingMask)} fov={cam.fieldOfView:F0} rt={(cam.targetTexture ? cam.targetTexture.name : "-")})");
            else if (c is Animator a) sb.Append($"(en={a.enabled} ctrl={(a.runtimeAnimatorController ? a.runtimeAnimatorController.name : "-")})");
            else if (c is Canvas cv) sb.Append($"(mode={cv.renderMode} cam={(cv.worldCamera ? cv.worldCamera.name : "-")})");
            else if (c is UnityEngine.UI.Graphic g) sb.Append($"(en={g.enabled} col={g.color} tex={(g.mainTexture ? g.mainTexture.name : "-")})");
        }
        sb.AppendLine();
        if (level >= depth) return;
        for (int i = 0; i < t.childCount; i++) TreeNode(sb, t.GetChild(i), level + 1, depth);
    }

    // The player car's chassis mesh as OBJ (car-local coordinates), its main texture as PNG, and the
    // driver's head position, for working out where the mirrors are.
    public static void CarObj(string file) {
        var f = GameState.Follow;
        if (f == null || f.racingContext.vehicle == null) return;
        var car = f.racingContext.vehicle.transform;
        var chassis = car.Find("Car_chasis");
        var mf = chassis != null ? chassis.GetComponent<MeshFilter>() : null;
        if (mf == null || mf.sharedMesh == null) { Plugin.Warn("carobj: no chassis mesh"); return; }
        var m = mf.sharedMesh;
        if (!m.isReadable) { Plugin.Warn("carobj: mesh not readable"); return; }
        var sb = new StringBuilder();
        var toCar = car.worldToLocalMatrix * chassis.localToWorldMatrix;
        var old = System.Threading.Thread.CurrentThread.CurrentCulture;
        System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var v in m.vertices) { var p = toCar.MultiplyPoint3x4(v); sb.AppendLine($"v {p.x:F4} {p.y:F4} {p.z:F4}"); }
        foreach (var n in m.normals) { var p = toCar.MultiplyVector(n).normalized; sb.AppendLine($"vn {p.x:F4} {p.y:F4} {p.z:F4}"); }
        foreach (var uv in m.uv) sb.AppendLine($"vt {uv.x:F4} {uv.y:F4}");
        for (int s = 0; s < m.subMeshCount; s++) {
            sb.AppendLine($"g sub{s}");
            var tri = m.GetTriangles(s);
            for (int i = 0; i < tri.Length; i += 3) sb.AppendLine($"f {tri[i] + 1}/{tri[i] + 1}/{tri[i] + 1} {tri[i + 1] + 1}/{tri[i + 1] + 1}/{tri[i + 1] + 1} {tri[i + 2] + 1}/{tri[i + 2] + 1}/{tri[i + 2] + 1}");
        }
        var cam = f.Cam().transform;
        var head = car.InverseTransformPoint(cam.position);
        sb.Insert(0, $"# camera(car-local) {head.x:F3} {head.y:F3} {head.z:F3} fwd {car.InverseTransformDirection(cam.forward)}\n");
        System.Threading.Thread.CurrentThread.CurrentCulture = old;
        File.WriteAllText(file, sb.ToString());
        var mat = chassis.GetComponent<Renderer>().sharedMaterial;
        Plugin.Log($"[NSGPVR] carobj {file}: {m.vertexCount} verts, mat {mat.name} props {string.Join(",", mat.GetTexturePropertyNames())}");
        foreach (var name in mat.GetTexturePropertyNames()) {
            var tex = mat.GetTexture(name);
            if (tex == null) continue;
            var prev = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var t2 = new Texture2D(tex.width, tex.height, TextureFormat.RGB24, false);
            t2.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(Path.ChangeExtension(file, null) + "_" + name.Trim('_') + ".png", t2.EncodeToPNG());
            Object.Destroy(t2);
        }
    }

    public static void Sky() {
        var sb = new StringBuilder("[NSGPVR] ===== sky\n");
        sb.AppendLine($"  skybox={(RenderSettings.skybox ? RenderSettings.skybox.name + "/" + RenderSettings.skybox.shader.name : "-")} fog={RenderSettings.fog} fogColor={RenderSettings.fogColor} mode={RenderSettings.fogMode} ambient={RenderSettings.ambientLight}");
        foreach (var w in Object.FindObjectsOfType<TrackWeather>(true)) {
            sb.AppendLine($"  TrackWeather {PathOf(w.transform)} dome={(w.skyDome ? PathOf(w.skyDome.transform) : "-")}");
            if (w.skyDome) TreeNode(sb, w.skyDome.transform, 0, 1);
        }
        var f = GameState.Follow;
        if (f != null) { var c = f.Cam(); sb.AppendLine($"  follow cam {c.name} clear={c.clearFlags} bg={c.backgroundColor} far={c.farClipPlane}"); }
        if (VrRig.I != null && VrRig.I.Eye != null) { var e = VrRig.I.Eye; sb.AppendLine($"  eye clear={e.clearFlags} bg={e.backgroundColor} far={e.farClipPlane} mask={Mask(e.cullingMask)}"); }
        Plugin.Log(sb.ToString());
    }
}

// Once a second: a log line and BepInEx/nsgpvr_state.json for the test scripts.
internal sealed class Status : MonoBehaviour {
    float next, nextCmd;

    // Test hook: BepInEx/nsgpvr_cmd.txt, one command per line, consumed when read.
    //   shot <abs path.png> | dump | recenter | race on|off
    void Commands() {
        if (Time.unscaledTime < nextCmd) return;
        nextCmd = Time.unscaledTime + 0.25f;
        var path = Path.Combine(Paths.BepInExRootPath, "nsgpvr_cmd.txt");
        if (!File.Exists(path)) return;
        string[] lines;
        try { lines = File.ReadAllLines(path); File.Delete(path); } catch { return; }
        foreach (var raw in lines) {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            Plugin.Log("[NSGPVR] cmd " + line);
            if (!TestSession) { TestSession = true; Plugin.Log("[NSGPVR] test hooks in use: leaderboard uploads blocked for this session"); }
            var sp = line.IndexOf(' ');
            var cmd = sp < 0 ? line : line.Substring(0, sp);
            var arg = sp < 0 ? "" : line.Substring(sp + 1).Trim();
            switch (cmd) {
                case "shot": if (VrRig.I != null) VrRig.I.PendingShot = arg; break;
                case "dump": Diag.Dump("command"); break;
                case "recenter": VrRig.I?.Recenter(); break;
                case "race": VrRig.I?.SetRaceToggle(arg != "off"); break;
                case "capture": if (VrRig.I != null) VrRig.I.CaptureEnabled = arg != "off"; break;
                case "xrstop": Xr.Stop(); break;
                case "followcfg": { var f = GameState.Follow; if (f != null) f.chosenConfig.value = int.Parse(arg); break; }
                case "hud": Plugin.C.HudPanel.Value = arg != "off"; VrRig.I?.RefreshHud(); break;
                case "eye":if (VrRig.I != null && VrRig.I.Eye != null) VrRig.I.Eye.enabled = arg != "off"; break;
                case "mirror": UnityEngine.XR.XRSettings.gameViewRenderMode = (UnityEngine.XR.GameViewRenderMode)int.Parse(arg); break;
                case "pitview": PitView(arg != "off"); break;
                case "helmet": forceHelmet = arg != "off"; break;
                case "hidehelmet": if (VrRig.I != null) VrRig.I.HelmetHiding = arg != "off"; break;
                case "tree": { var sp2 = arg.LastIndexOf(' '); int d; if (sp2 > 0 && int.TryParse(arg.Substring(sp2 + 1), out d)) Diag.Tree(arg.Substring(0, sp2), d); else Diag.Tree(arg, 3); break; }
                case "sky": Diag.Sky(); break;
                case "test": break;   // marks the session as a test run
                case "menu": VrRig.I?.MenuCommand(arg); break;
                case "mirrorshot": VrRig.I?.SaveMirrors(arg); break;
                case "carobj": Diag.CarObj(arg); break;
                // Runs the game's own mid-race pit stop (transition, car animation, minigame).
                case "pitstop": {
                    var f = GameState.Follow;
                    if (f == null) break;
                    var v = f.racingContext.vehicle;
                    // As the pit lane trigger does: move the pit box to the team's garage.
                    if (PittingTrigger.inst != null) HarmonyLib.AccessTools.Method(typeof(PittingTrigger), "PlaceGarage")?.Invoke(PittingTrigger.inst, new object[] { v });
                    f.racingContext.pitMinigame.PlayMinigame();
                    break;
                }
                case "leavepit": { var f = GameState.Follow; if (f != null) f.racingContext.pitMinigame.TryLeavePit(); break; }
                case "uiobj":{ var sp2 = arg.LastIndexOf(' '); SetObj(arg.Substring(0, sp2), arg.Substring(sp2 + 1) != "off"); break; }
            }
        }
    }

    bool forceHelmet;

    // Set by the first test hook command. Test runs drive Hot Lap, whose lap times go to the Steam
    // leaderboards; a session that has been driven by the tests never uploads one.
    internal static bool TestSession;

    [HarmonyLib.HarmonyPatch(typeof(LeaderboardImpl), nameof(LeaderboardImpl.RecordTime))]
    static class BlockUploads {
        static bool Prefix(ref bool __result) {
            if (!TestSession) return true;
            Plugin.Log("[NSGPVR] leaderboard upload blocked (test session)");
            __result = false;
            return false;
        }
    }

    // Test hook: show the pit camera and minigame UI as a pit stop does, without running the pit logic.
    static void PitView(bool on) {
        var f = GameState.Follow;
        if (f == null) return;
        var rc = f.racingContext;
        rc.pitCamera.gameObject.SetActive(on);
        rc.mainCamera.enabled = !on;
        rc.pitMinigame.mainCanvas.SetActive(on);
    }

    // Test hook: activate a GameObject by path (root/child/...), inactive ones included.
    static void SetObj(string path, bool on) {
        var parts = path.Split(new[] { '/' }, 2);
        foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) {
            if (root.name != parts[0]) continue;
            var t = parts.Length > 1 ? root.transform.Find(parts[1]) : root.transform;
            if (t != null) { t.gameObject.SetActive(on); return; }
        }
        Plugin.Warn("uiobj: not found " + path);
    }

    // Test hook: show the helmet as the game does in the pits (it hides it for the onboard camera).
    void LateUpdate() {
        if (!forceHelmet) return;
        var f = GameState.Follow;
        if (f != null && f.racingContext.Control != null) f.racingContext.Control.helmet.SetActive(true);
    }

    void Update() {
        Commands();
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 1f;
        var r = VrRig.I;
        if (r == null) return;
        var f = GameState.Follow;
        var rig = r.Rig ? r.Rig.position : Vector3.zero;
        string line = $"xr={Xr.Running} mode={r.Mode} reason={r.ModeReason} cam={GameState.CameraState} race={GameState.RaceState} paused={GameState.RacePaused} " +
            $"cfg={GameState.FollowConfig} head={(r.HeadValid ? r.HeadLocalPos.ToString("F2") : "none")} rig={rig:F1} shots={r.ScreenFrames}";
        if (Plugin.C.VerboseLog.Value) Plugin.Log("[NSGPVR] status " + line);
        if (!Plugin.C.StatusFile.Value) return;
        var old = System.Threading.Thread.CurrentThread.CurrentCulture;
        System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        var json = "{" + (
            $"\"time\":{Time.unscaledTime:F1},\"xr\":{(Xr.Running ? "true" : "false")},\"device\":\"{XRSettings.loadedDeviceName}\"," +
            $"\"mode\":\"{r.Mode}\",\"reason\":\"{r.ModeReason}\",\"cameraState\":\"{GameState.CameraState}\",\"raceState\":\"{GameState.RaceState}\"," +
            $"\"paused\":{GameState.RacePaused},\"followConfig\":{GameState.FollowConfig},\"follow\":{(f != null ? "true" : "false")}," +
            $"\"headValid\":{(r.HeadValid ? "true" : "false")},\"head\":[{r.HeadLocalPos.x:F3},{r.HeadLocalPos.y:F3},{r.HeadLocalPos.z:F3}]," +
            $"\"rig\":[{rig.x:F2},{rig.y:F2},{rig.z:F2}],\"pit\":{(r.PitView != null ? "true" : "false")},\"menu\":\"{GameState.ActiveRaceMenu()}\",\"helmetHidden\":{r.HelmetHidden},\"fade\":{r.Fade:F2},\"fadePeak\":{r.TakeFadePeak():F2},\"mirrors\":{r.MirrorsActive},\"rearView\":{(r.RearViewShowing ? "true" : "false")},\"settingsOpen\":{(r.MenuOpen ? "true" : "false")},\"settingsTab\":\"{r.MenuTab}\",\"cursor\":{(ScreenCursor.Showing ? "true" : "false")},\"quitArmed\":{(QuitGuard.Armed ? "true" : "false")},\"toast\":{(ScreenToast.Showing ? "true" : "false")},\"cursorWhy\":\"{ScreenCursor.Why}\",\"inBox\":{(r.CarInPitBox ? "true" : "false")},\"padPrompts\":{(TWK.MouseControllerHide == 1 ? "true" : "false")},\"screenFrames\":{r.ScreenFrames},\"hudCanvases\":{r.HudCanvases},\"followConfigs\":{(f != null && f.configs != null ? f.configs.Length : 0)}}}");
        System.Threading.Thread.CurrentThread.CurrentCulture = old;
        try { File.WriteAllText(Path.Combine(Paths.BepInExRootPath, "nsgpvr_state.json"), json); } catch { }
    }
}
}
