using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace NsgpVr {
// Starts Unity's OpenXR plugin at runtime (the game ships without XR settings).
// Same sequence as uuvr's XrPluginToggler.
internal static class Xr {
    static XRGeneralSettings general;
    static XRManagerSettings manager;
    public static bool Running { get; private set; }
    public static string Error = "";

    public static bool Start(float renderScale) {
        try {
            general = ScriptableObject.CreateInstance<XRGeneralSettings>();
            manager = ScriptableObject.CreateInstance<XRManagerSettings>();
            general.Manager = manager;
            OpenXRSettings.Instance.renderMode = OpenXRSettings.RenderMode.MultiPass;
            var loader = ScriptableObject.CreateInstance<OpenXRLoader>();
#pragma warning disable CS0618
            manager.loaders.Add(loader);
#pragma warning restore CS0618
            manager.InitializeLoaderSync();
            if (manager.activeLoader == null) { Error = "OpenXR loader did not initialize (is a runtime active?)"; return false; }
            manager.StartSubsystems();
            Running = true;
            XRSettings.eyeTextureResolutionScale = renderScale;
            // The desktop window keeps the flat game; the headset gets our cameras.
            XRSettings.gameViewRenderMode = GameViewRenderMode.None;
            Plugin.Log($"OpenXR started: device={XRSettings.loadedDeviceName} eye={XRSettings.eyeTextureWidth}x{XRSettings.eyeTextureHeight} scale={renderScale}");
            return true;
        } catch (Exception e) {
            Error = e.Message;
            Plugin.Log("OpenXR start failed: " + e);
            return false;
        }
    }

    public static void Stop() {
        if (!Running) return;
        try { manager.StopSubsystems(); manager.DeinitializeLoader(); } catch (Exception e) { Plugin.Log("OpenXR stop: " + e.Message); }
        Running = false;
    }

    static readonly List<XRInputSubsystem> inputs = new List<XRInputSubsystem>();
    public static void SetDeviceOrigin() {
        SubsystemManager.GetInstances(inputs);
        foreach (var s in inputs) s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Device);
    }

    // Head pose in the runtime's local (seated) space.
    public static bool HeadPose(out Vector3 pos, out Quaternion rot) {
        var head = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
        pos = Vector3.zero; rot = Quaternion.identity;
        if (!head.isValid) return false;
        bool ok = head.TryGetFeatureValue(CommonUsages.centerEyeRotation, out rot);
        if (!head.TryGetFeatureValue(CommonUsages.centerEyePosition, out pos)) pos = Vector3.zero;
        return ok;
    }
}
}
