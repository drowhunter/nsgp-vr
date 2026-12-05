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
        reason = "race camera";
        return true;
    }
}
}
