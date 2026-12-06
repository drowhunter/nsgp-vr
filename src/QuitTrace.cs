using System.Text;
using HarmonyLib;
using Rewired;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NsgpVr {
// Diagnostic: when the game quits, log what asked for it (stack), the selected UI element and every
// action player 1 has pressed or deflected that frame. Added to find a quit on the title screen when
// A is pressed on a wheel through NsgpWheel.
static class QuitTrace {
    internal static void Patch(Harmony h) {
        h.Patch(AccessTools.Method(typeof(Application), nameof(Application.Quit), new System.Type[0]),
            prefix: new HarmonyMethod(typeof(QuitTrace), nameof(Prefix)));
    }

    static void Prefix() {
        var sb = new StringBuilder("[NSGPVR] game is quitting\n");
        try {
            var es = EventSystem.current;
            var selected = es != null ? es.currentSelectedGameObject : null;
            sb.Append("  selected UI: ").Append(selected != null ? Path(selected.transform) : "none").Append('\n');
            if (ReInput.isReady) {
                var p = ReInput.players.GetPlayer(0);
                sb.Append("  player 1 controllers:");
                foreach (var c in p.controllers.Controllers) sb.Append(' ').Append(c.name);
                sb.Append("\n  player 1 input:");
                foreach (var a in ReInput.mapping.Actions) {
                    bool b = p.GetButton(a.id) || p.GetButtonDown(a.id) || p.GetButtonUp(a.id) || p.GetNegativeButton(a.id);
                    float v = p.GetAxis(a.id);
                    if (b || Mathf.Abs(v) > 0.01f) sb.Append(' ').Append(a.name).Append('=').Append(v.ToString("F2"));
                }
                sb.Append('\n');
            }
            sb.Append("  last scene: ").Append(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name).Append('\n');
        } catch (System.Exception e) { sb.Append("  (").Append(e.Message).Append(")\n"); }
        sb.Append(System.Environment.StackTrace);
        Plugin.Log(sb.ToString());
    }

    static string Path(Transform t) {
        var s = t.name;
        for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
        return s;
    }
}
}
