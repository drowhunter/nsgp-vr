using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace NsgpVr {
[BepInPlugin("local.nsgp.vr", "New Star GP VR", Version)]
public sealed class Plugin : BaseUnityPlugin {
    public const string Version = "0.1.0";
    internal static Plugin P;
    internal static Cfg C;

    internal static void Log(string s) { P.Logger.LogInfo(s); }
    internal static void Warn(string s) { P.Logger.LogWarning(s); }

    void Awake() {
        P = this;
        C = new Cfg(Config);
        if (!C.Enabled.Value) { Log("disabled in config"); return; }
        new Harmony("local.nsgp.vr").PatchAll(typeof(Plugin).Assembly);
        var go = new GameObject("NSGPVR");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideAndDontSave;
        go.AddComponent<VrRig>();
        Log($"NSGPVR {Version} loaded");
    }
}
}
