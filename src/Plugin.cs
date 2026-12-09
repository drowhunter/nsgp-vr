using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace NsgpVr {
[BepInPlugin("local.nsgp.vr", "New Star GP VR", Version)]
[BepInDependency("local.nsgp.directinput", BepInDependency.DependencyFlags.SoftDependency)] // NsgpWheel loads first, see PadPrompts
public sealed class Plugin : BaseUnityPlugin {
    public const string Version = "0.6.1";
    internal static Plugin P;
    internal static Cfg C;

    internal static void Log(string s) { P.Logger.LogInfo(s); }
    internal static void Warn(string s) { P.Logger.LogWarning(s); }

    void Awake() {
        P = this;
        C = new Cfg(Config);
        if (!C.Enabled.Value) { Log("disabled in config"); return; }
        // F8 opens NsgpWheel's setup menu; earlier versions used it for this menu too.
        if (C.MenuKey.Value == KeyCode.F8 && BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("local.nsgp.directinput")) {
            C.MenuKey.Value = KeyCode.F7;
            Log("settings menu key moved from F8 to F7 (F8 opens NsgpWheel's setup)");
        }
        var harmony = new Harmony("local.nsgp.vr");
        harmony.PatchAll(typeof(Plugin).Assembly);
        try { QuitTrace.Patch(harmony); } catch (System.Exception e) { Warn("quit trace patch failed: " + e.Message); }
        try { PadPrompts.PatchWheel(harmony); } catch (System.Exception e) { Warn("NsgpWheel patch failed: " + e.Message); }
        var go = new GameObject("NSGPVR");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideAndDontSave;
        go.AddComponent<VrRig>();
        go.AddComponent<CursorClip>();
        Log($"NSGPVR {Version} loaded");
    }
}
}
