using System;
using UnityEngine;

namespace NsgpVr {
// Reads the game's own state (TWK tweak variables, FollowCam) without throwing before they exist.
internal static class GameState {
    public static string CameraState => Safe(() => TWK.CameraState);
    public static string RaceState => Safe(() => TWK.RaceState);
    public static int RacePaused { get { try { return TWK.RacePaused; } catch { return 0; } } }

    static string Safe(Func<string> f) { try { return f() ?? ""; } catch { return ""; } }

    public static FollowCam Follow {
        get {
            var f = FollowCam.inst;
            return f != null && f.isActiveAndEnabled && f.Cam() != null ? f : null;
        }
    }

    public static int FollowConfig {
        get { var f = Follow; try { return f != null && f.chosenConfig != null ? f.chosenConfig.value : -1; } catch { return -1; } }
    }

    // True while the in-race chase/onboard camera is what the player is looking at.
    public static bool RaceCamLive(out string reason) {
        var f = Follow;
        if (f == null) { reason = "no FollowCam"; return false; }
        if (CameraState != "Race") { reason = "CameraState=" + CameraState; return false; }
        if (RacePaused != 0) { reason = "paused"; return false; }
        if (f.racingContext == null || f.racingContext.Control == null) { reason = "no car"; return false; }
        var menu = ActiveRaceMenu();
        if (menu != null) { reason = "menu " + menu; return false; }
        reason = "race camera";
        return true;
    }

    // The pit stop camera while the pit minigame is on screen (mid-race pit stop), else null.
    public static Camera PitCam(FollowCam f) {
        try {
            var rc = f != null ? f.racingContext : null;
            var pc = rc != null ? rc.pitCamera : null;
            return pc != null && pc.gameObject.activeInHierarchy ? pc : null;
        } catch { return null; }
    }

    // The racing scene's RaceMenus root (results, leaderboards, hints, pause...).
    static GameObject raceMenus;
    public static GameObject RaceMenus {
        get {
            if (raceMenus == null) raceMenus = GameObject.Find("RaceMenus");
            return raceMenus;
        }
    }

    // Full-screen menus shown while the race camera is still live (after the finish): these go on the
    // virtual screen. Other RaceMenus canvases (hints) go on the HUD panel.
    static readonly string[] screenMenus = {
        "ResultsMenu", "FinanceMenu", "TrophiesMenu", "EventCompleteMessage", "HotLapLeaderboard",
        "SeasonLeaderboard", "AllTrophiesDilemma", "Interstitial", "ReplayPanel",
    };
    public static bool IsScreenMenu(string name) => Array.IndexOf(screenMenus, name) >= 0;

    public static string ActiveRaceMenu() {
        var root = RaceMenus;
        if (root == null || !root.activeInHierarchy) return null;
        foreach (var name in screenMenus) {
            var t = root.transform.Find(name);
            if (t == null || !t.gameObject.activeInHierarchy) continue;
            var cv = t.GetComponentInChildren<Canvas>(false);
            if (cv != null && cv.enabled) return name;
        }
        return null;
    }
}
}
