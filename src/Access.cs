using HarmonyLib;
using UnityEngine;

namespace NsgpVr {
// Fields that are private in the shipped Assembly-CSharp.
internal static class Access {
    static readonly AccessTools.FieldRef<FollowCam, Camera> followCam = AccessTools.FieldRefAccess<FollowCam, Camera>("cam");
    static readonly AccessTools.FieldRef<UICamera, Camera> uiVia = AccessTools.FieldRefAccess<UICamera, Camera>("visibleVia");
    public static Camera Cam(this FollowCam f) => followCam(f);
    public static Camera Via(this UICamera u) => uiVia(u);
}
}
