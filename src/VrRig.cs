using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace NsgpVr {
internal enum Mode { Off, Screen, Race }

// Owns the one stereo camera the headset sees.
//  Screen: the camera sits in an empty space looking at a panel that shows the desktop window.
//  Race:   the camera rides along with FollowCam (yaw only) and the head pose moves it in 6DOF.
// Every game camera is kept flat (stereoTargetEye = None) so the desktop window is the normal game.
[DefaultExecutionOrder(32000)]
internal sealed class VrRig : MonoBehaviour {
    public const int Layer = 29;   // unused by the game (31 is its Debug layer)
    // Empty space for the virtual screen. Kept near the origin: at y=-20000 float precision is ~2 mm,
    // which made the screen jitter vertically with head movement.
    internal static readonly Vector3 ScreenSpace = new Vector3(0f, -1000f, 0f);

    internal static VrRig I;
    internal Mode Mode = Mode.Off;
    internal string ModeReason = "";
    internal Transform Rig;
    internal Camera Eye;
    internal Vector3 HeadLocalPos;
    internal Quaternion HeadLocalRot = Quaternion.identity;
    internal bool HeadValid;
    internal int ScreenFrames;
    internal bool CaptureEnabled = true;
    bool captureLogged;
    internal string PendingShot;   // test hook: PNG path for the next window copy

    Canvas screenCanvas;
    Camera windowCam;
    RawImage screenImage;
    RenderTexture screenRT;
    UnityEngine.Rendering.CommandBuffer copyWindow;
    HudPanel hud;
    Mirrors mirrors;
    RearView rearView;
    Menu menu;
    internal bool RearViewShowing => rearView != null && rearView.Showing;
    internal bool MenuOpen => menu != null && menu.Open;
    internal string MenuItem => menu != null ? menu.ItemName : "";
    internal bool MenuBlocksInput => menu != null && menu.BlocksInput;
    internal string MenuTab => menu != null ? menu.TabName : "";
    internal void MenuCommand(string arg) { menu?.Command(arg); }
    internal int MirrorsActive => mirrors != null ? mirrors.Active : 0;
    internal void SaveMirrors(string prefix) { if (mirrors != null) mirrors.Save(prefix); }
    internal void SaveRearView(string file) { if (rearView != null) rearView.Save(file); }
    internal float RearTailZ => rearView != null ? rearView.TailZ() : 0f;
    Vector3 recenterPos;
    float recenterYaw;
    bool needRecenter = true, raceToggledOff, mirrorSet;
    int pendingFrames;
    Mode pending = Mode.Screen;
    Vector3 smoothPos;
    Camera raceSource;
    internal Camera PitView;   // the pit stop camera while the pit minigame is up
    Vector3 seatLocal, seatFwd;
    Transform seatCar;
    int seatConfig = -2;
    Renderer[] hiddenHelmet, helmetRenderers;
    GameObject helmetObj;
    internal bool HelmetHiding = true;
    internal int HelmetHidden;   // renderers hidden at the last eye render (test hook)

    IEnumerator Start() {
        I = this;
        yield return null;
        // Every game camera must be flat before XR starts: a stereo camera (Unity's default) renders
        // into the headset and reports the headset's FOV and size to the game's layout code.
        if (Plugin.C.NoXr.Value) { gameObject.AddComponent<Status>(); Plugin.Log("NoXr: OpenXR not started"); yield break; }
        FlattenAllCameras();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => FlattenAllCameras();
        Camera.onPreCull += c => {
            if (c == Eye) HideHelmet(true);
            else if (c.stereoTargetEye != StereoTargetEyeMask.None && !c.name.StartsWith("NsgpVr")) FlattenCamera(c);
        };
        Camera.onPostRender += c => { if (c == Eye) HideHelmet(false); };
        if (!Xr.Start(Plugin.C.RenderScale.Value)) { Plugin.Warn("VR not started: " + Xr.Error); yield break; }
        Xr.SetDeviceOrigin();
        Build();
        hud = gameObject.AddComponent<HudPanel>();
        mirrors = gameObject.AddComponent<Mirrors>();
        rearView = gameObject.AddComponent<RearView>();
        menu = gameObject.AddComponent<Menu>();
        gameObject.AddComponent<Binds>();
        gameObject.AddComponent<Status>();
        Application.onBeforeRender += OnBeforeRender;
        SetMode(Mode.Screen, "startup");
        StartCoroutine(CaptureWindow());
    }

    void OnApplicationQuit() { Xr.Stop(); }

    internal int HudCanvases => hud != null ? hud.Redirected : 0;
    internal float Fade => hud != null ? hud.Fade : 0f;
    internal bool CarInPitBox => hud != null && hud.CarInPitBox;
    internal float TakeFadePeak() { if (hud == null) return 0f; var p = hud.FadePeak; hud.FadePeak = 0f; return p; }
    internal void RefreshHud() { if (hud != null) hud.OnMode(Mode); }
    internal void Recenter() { needRecenter = true; Plugin.Log("recenter"); }
    internal void SetRaceToggle(bool on) { raceToggledOff = !on; Plugin.Log("race VR " + (on ? "on" : "off")); }

    void Build() {
        Rig = new GameObject("NsgpVrRig").transform;
        DontDestroyOnLoad(Rig.gameObject);
        Eye = new GameObject("NsgpVrEye").AddComponent<Camera>();
        Eye.transform.SetParent(Rig, false);
        Eye.stereoTargetEye = StereoTargetEyeMask.Both;
        Eye.depth = 100;
        XRDevice.DisableAutoXRCameraTracking(Eye, true);

        // An empty flat camera that only clears the game window. When no game camera draws to the window
        // (the Race Tips loading screen once the track has loaded), Unity lays Screen Space Overlay canvases
        // out at the eye texture's size and stops updating the window, so the virtual screen kept showing
        // the loading spinner instead of the "continue" button.
        windowCam = new GameObject("NsgpVrWindow").AddComponent<Camera>();
        windowCam.transform.SetParent(Rig, false);
        windowCam.stereoTargetEye = StereoTargetEyeMask.None;
        windowCam.depth = -1000;
        windowCam.cullingMask = 0;
        windowCam.clearFlags = CameraClearFlags.SolidColor;
        windowCam.backgroundColor = Color.black;
        windowCam.useOcclusionCulling = false;

        var cgo = new GameObject("NsgpVrScreen", typeof(RectTransform));
        cgo.layer = Layer;
        cgo.transform.SetParent(Rig, false);
        screenCanvas = cgo.AddComponent<Canvas>();
        screenCanvas.renderMode = RenderMode.WorldSpace;
        screenCanvas.worldCamera = Eye;
        var igo = new GameObject("Image", typeof(RectTransform));
        igo.layer = Layer;
        igo.transform.SetParent(cgo.transform, false);
        screenImage = igo.AddComponent<RawImage>();
        var r = (RectTransform)igo.transform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        ScreenCursor.Create(r);
        ScreenToast.Create(r);
    }

    // ---- mode ----

    void SetMode(Mode m, string reason) {
        if (m == Mode && reason == ModeReason) return;
        var old = Mode;
        Mode = m; ModeReason = reason;
        Plugin.Log($"[NSGPVR] mode={m} reason={reason}");
        screenCanvas.gameObject.SetActive(m == Mode.Screen);
        windowCam.enabled = m == Mode.Screen;
        if (m == Mode.Race) {
            raceSource = GameState.Follow.Cam();
            smoothPos = GameState.Follow.transform.position;
            if (Diag.FirstRaceDump) { Diag.FirstRaceDump = false; Diag.Dump("entering race view"); }
        } else {
            raceSource = null;
            PitView = null;
            Eye.clearFlags = CameraClearFlags.SolidColor;
            Eye.cullingMask = 1 << Layer;
            Eye.nearClipPlane = 0.05f; Eye.farClipPlane = 100f;
            Rig.SetPositionAndRotation(ScreenSpace, Quaternion.identity);
            Rig.localScale = Vector3.one;
        }
        if (old != m) hud.OnMode(m);
    }

    void DecideMode() {
        string reason;
        bool race = GameState.RaceCamLive(out reason);
        if (race && !Plugin.C.RaceVr.Value) { race = false; reason = "Race.Enabled=false"; }
        if (race && raceToggledOff) { race = false; reason = "toggled off (hotkey)"; }
        if (race && PadPrompts.WheelSetupOpen) { race = false; reason = "wheel setup"; }
        var want = race ? Mode.Race : Mode.Screen;
        if (want == Mode) { pendingFrames = 0; ModeReason = reason; return; }
        // A few frames of agreement so camera swaps at the countdown don't flicker.
        if (want != pending) { pending = want; pendingFrames = 0; }
        if (++pendingFrames >= 3) SetMode(want, reason);
    }

    // ---- per frame ----

    void Update() {
        if (!Xr.Running || Rig == null) return;
        if (Input.GetKeyDown(Plugin.C.RecenterKey.Value)) { needRecenter = true; Plugin.Log("recenter"); }
        if (Input.GetKeyDown(Plugin.C.ToggleRaceVrKey.Value)) {
            // Only where the change shows. Pressed by mistake in a menu (it is next to the settings menu's
            // F3), it did nothing visible there, and then the race started on the virtual screen.
            if (GameState.RaceCamLive(out string why)) SetRaceToggle(raceToggledOff);
            else Plugin.Log($"[NSGPVR] {Plugin.C.ToggleRaceVrKey.Value} ignored: not in a race ({why})");
        }
        if (Input.GetKeyDown(Plugin.C.DumpKey.Value)) Diag.Dump("hotkey");
        UpdateHead();
    }

    void LateUpdate() {
        if (!Xr.Running || Rig == null) return;
        if (!mirrorSet && XRSettings.gameViewRenderMode != GameViewRenderMode.None) {
            Plugin.Log("gameViewRenderMode was " + XRSettings.gameViewRenderMode + "; setting None");
            XRSettings.gameViewRenderMode = GameViewRenderMode.None;
            mirrorSet = true;
        }
        KeepGameCamerasFlat();
        DecideMode();
        if (Mode == Mode.Race) FollowRaceCamera();
        else LayoutScreen();
        UpdateHead();
    }

    void OnBeforeRender() { if (Rig != null) UpdateHead(); }

    void KeepGameCamerasFlat() {
        foreach (var c in Camera.allCameras) if (c != Eye && !c.name.StartsWith("NsgpVr")) FlattenCamera(c);
    }

    void FlattenAllCameras() {
        int n = 0;
        foreach (var c in Resources.FindObjectsOfTypeAll<Camera>()) {
            if (c == Eye || c.name.StartsWith("NsgpVr")) continue;
            if (c.stereoTargetEye != StereoTargetEyeMask.None) n++;
            FlattenCamera(c);
        }
        if (n > 0) Plugin.Log($"flattened {n} cameras");
    }

    static void FlattenCamera(Camera c) {
        if (c.stereoTargetEye != StereoTargetEyeMask.None) {
            c.stereoTargetEye = StereoTargetEyeMask.None;
            // A stereo camera takes the eye texture's aspect; it sticks unless reset.
            c.ResetAspect();
        }
        if ((c.cullingMask & (1 << Layer)) != 0) c.cullingMask &= ~(1 << Layer);
    }

    void UpdateHead() {
        Vector3 pos; Quaternion rot;
        HeadValid = Xr.HeadPose(out pos, out rot);
        if (!HeadValid) return;
        if (needRecenter) {
            needRecenter = false;
            recenterPos = pos;
            recenterYaw = rot.eulerAngles.y;
        }
        var undoYaw = Quaternion.Euler(0f, -recenterYaw, 0f);
        HeadLocalPos = undoYaw * (pos - recenterPos);
        HeadLocalRot = undoYaw * rot;
        Eye.transform.localPosition = HeadLocalPos;
        Eye.transform.localRotation = HeadLocalRot;
    }

    void FollowRaceCamera() {
        var f = GameState.Follow;
        if (f == null || raceSource == null) return;
        var t = f.transform;
        var pos = t.position;
        var fwd = t.forward;
        PitView = GameState.PitCam(f);
        // In the pit stop the game pins the car in place but keeps giving it a velocity, and the race
        // camera, which leads the car by its velocity, drifts ahead of the nose. There, sit at the
        // camera's usual place relative to the car (learned while racing) instead.
        Transform car = null;
        try { car = f.racingContext.vehicle != null ? f.racingContext.vehicle.transform : null; } catch { }
        if (car != null) {
            int cfg = GameState.FollowConfig;
            if (PitView == null) {
                var lp = car.InverseTransformPoint(pos); var lf = car.InverseTransformDirection(fwd);
                if (cfg != seatConfig || car != seatCar) { seatLocal = lp; seatFwd = lf; seatConfig = cfg; seatCar = car; }
                else { seatLocal = Vector3.Lerp(seatLocal, lp, 0.05f); seatFwd = Vector3.Lerp(seatFwd, lf, 0.05f); }
            } else if (car == seatCar && cfg == seatConfig) {
                pos = car.TransformPoint(seatLocal); fwd = car.TransformDirection(seatFwd);
            }
        }
        if (!Plugin.C.FollowPitch.Value) fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-6f) fwd = Rig.forward;
        var rot = Quaternion.LookRotation(fwd.normalized, Vector3.up);
        var target = pos + rot * new Vector3(0f, Plugin.C.SeatUp.Value, Plugin.C.SeatForward.Value);
        float s = Plugin.C.PositionSmoothing.Value;
        // Teleports (into and out of the pit box) snap instead of gliding across the track.
        smoothPos = s > 0f && (target - smoothPos).sqrMagnitude < 400f ? Vector3.Lerp(target, smoothPos, s) : target;
        Rig.SetPositionAndRotation(smoothPos, rot);
        Rig.localScale = Vector3.one * Plugin.C.WorldScale.Value;

        // Draw what the game camera draws. During a pit stop the game renders through its pit camera,
        // which also shows the pit crew layer; its UI goes to the HUD panel instead.
        // The pit camera looks down at the car and leaves out the sky dome (FarScenery); in the headset you
        // can look up, and without the dome the race camera's background colour (green on some tracks)
        // fills the sky. Keep the dome, and the race camera's clear, in the pits too.
        var look = raceSource;
        if (PitView != null) {
            int ui = LayerMask.GetMask("UI", "LateUI");
            Eye.cullingMask = (PitView.cullingMask | (raceSource.cullingMask & LayerMask.GetMask("FarScenery"))) & ~ui & ~(1 << Layer);
        } else
            Eye.cullingMask = raceSource.cullingMask & ~(1 << Layer);   // the HUD panel has its own overlay camera
        Eye.cullingMask |= 1 << Mirrors.QuadLayer;
        Eye.clearFlags = look.clearFlags == CameraClearFlags.Nothing ? CameraClearFlags.Skybox : look.clearFlags;
        Eye.backgroundColor = look.backgroundColor;
        Eye.nearClipPlane = Mathf.Min(raceSource.nearClipPlane, 0.1f);
        Eye.farClipPlane = raceSource.farClipPlane;
    }

    // The onboard camera puts the head inside the driver's helmet. The game hides the helmet for that
    // camera, but shows it again in the pits and when looking around; hide it from the VR eye only,
    // whenever the race view uses a hide-driver camera config.
    void HideHelmet(bool hide) {
        if (!hide) {
            if (hiddenHelmet != null) foreach (var r in hiddenHelmet) if (r != null) r.forceRenderingOff = false;
            hiddenHelmet = null;
            return;
        }
        HelmetHidden = 0;
        if (Mode != Mode.Race) return;
        var f = GameState.Follow;
        try {
            if (f == null || f.Active() == null || !f.Active().hideDriver) return;
            var helmet = f.racingContext.Control.helmet;
            if (helmet == null || !helmet.activeInHierarchy) return;
            if (helmet != helmetObj) { helmetObj = helmet; helmetRenderers = helmet.GetComponentsInChildren<Renderer>(true); }
            if (!HelmetHiding) return;
            hiddenHelmet = helmetRenderers;
            HelmetHidden = hiddenHelmet.Length;
            foreach (var r in hiddenHelmet) if (r != null) r.forceRenderingOff = true;
        } catch { hiddenHelmet = null; }
    }

    void LayoutScreen() {
        Eye.backgroundColor = Plugin.C.ScreenBackground.Value;
        float aspect = screenRT != null ? (float)screenRT.height / screenRT.width : 9f / 16f;
        var rt = (RectTransform)screenCanvas.transform;
        rt.sizeDelta = new Vector2(1000f, 1000f * aspect);
        rt.localScale = Vector3.one * (Plugin.C.ScreenWidth.Value / 1000f);
        rt.localPosition = new Vector3(0f, Plugin.C.ScreenHeight.Value, Plugin.C.ScreenDistance.Value);
        rt.localRotation = Quaternion.identity;
        screenImage.uvRect = Plugin.C.ScreenFlipY.Value ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f);
    }

    // Copy the finished desktop frame (3D + all UI) into the screen panel's texture.
    IEnumerator CaptureWindow() {
        var eof = new WaitForEndOfFrame();
        while (true) {
            yield return eof;
            bool wantShot = PendingShot != null;
            if ((Mode != Mode.Screen || !CaptureEnabled) && !wantShot) continue;
            if (screenRT == null || screenRT.width != Screen.width || screenRT.height != Screen.height) {
                if (screenRT != null) Destroy(screenRT);
                if (copyWindow != null) { copyWindow.Release(); copyWindow = null; }
                screenRT = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
                screenRT.name = "NsgpVrScreenRT";
                screenImage.texture = screenRT;
            }
            // While XR runs, Unity limits a blit from the back buffer to the eye texture's size, which cut off
            // the right side of a 3840 wide window on a headset with 3072 wide eyes. ScreenCapture has no such
            // limit, but has been seen reading the wrong region, so use it only when the window doesn't fit.
            bool capture = XRSettings.eyeTextureWidth > 0 && (Screen.width > XRSettings.eyeTextureWidth || Screen.height > XRSettings.eyeTextureHeight);
            if (capture != captureLogged) {
                captureLogged = capture;
                Plugin.Log($"[NSGPVR] window {Screen.width}x{Screen.height}, eye {XRSettings.eyeTextureWidth}x{XRSettings.eyeTextureHeight}: copying by {(capture ? "ScreenCapture" : "blit")}");
            }
            if (capture) ScreenCapture.CaptureScreenshotIntoRenderTexture(screenRT);
            else {
                if (copyWindow == null) {
                    copyWindow = new UnityEngine.Rendering.CommandBuffer { name = "NSGPVR window copy" };
                    copyWindow.Blit(UnityEngine.Rendering.BuiltinRenderTextureType.CameraTarget, screenRT);
                }
                Graphics.ExecuteCommandBuffer(copyWindow);
            }
            ScreenFrames++;
            if (wantShot) { SavePng(screenRT, PendingShot); PendingShot = null; }
        }
    }


    internal static void SavePng(RenderTexture rt, string path) {
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        RenderTexture.active = prev;
        var px = tex.GetPixels32();   // the copy is upside down on D3D; flip rows
        var flipped = new Color32[px.Length];
        for (int y = 0; y < rt.height; y++) System.Array.Copy(px, y * rt.width, flipped, (rt.height - 1 - y) * rt.width, rt.width);
        tex.SetPixels32(flipped);
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Destroy(tex);
    }
}
}