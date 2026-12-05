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
            }
        }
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
            $"\"rig\":[{rig.x:F2},{rig.y:F2},{rig.z:F2}],\"screenFrames\":{r.ScreenFrames},\"hudCanvases\":{r.HudCanvases},\"followConfigs\":{(f != null && f.configs != null ? f.configs.Length : 0)}}}");
        System.Threading.Thread.CurrentThread.CurrentCulture = old;
        try { File.WriteAllText(Path.Combine(Paths.BepInExRootPath, "nsgpvr_state.json"), json); } catch { }
    }
}
}
