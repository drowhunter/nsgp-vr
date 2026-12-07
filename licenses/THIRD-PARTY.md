# Third-party components in NSGPVR

NSGPVR starts Unity's own OpenXR support at runtime. New Star GP ships without it, so these files are installed with the mod:

| File | What it is | License | Source |
|---|---|---|---|
| `BepInEx/plugins/NSGPVR/Uuvr.XR.Management.dll` | Unity XR Management (`com.unity.xr.management` 4.0.1), recompiled for game modding by uuvr | Unity Companion License ([com.unity.xr.management-LICENSE.md](com.unity.xr.management-LICENSE.md)); uuvr is GPL-3.0 ([uuvr-GPL-3.0.txt](uuvr-GPL-3.0.txt)) | <https://github.com/drowhunter/uuvr> (fork of <https://github.com/Raicuparta/uuvr>), folder `Uuvr.XR.Management` |
| `BepInEx/plugins/NSGPVR/Uuvr.XR.OpenXR.dll` | Unity OpenXR Plugin (`com.unity.xr.openxr` 1.4.2), recompiled for game modding by uuvr | Unity Companion License ([com.unity.xr.openxr-LICENSE.md](com.unity.xr.openxr-LICENSE.md)); uuvr is GPL-3.0 ([uuvr-GPL-3.0.txt](uuvr-GPL-3.0.txt)) | <https://github.com/drowhunter/uuvr>, folder `Uuvr.XR.OpenXR` |
| `NSGP_Data/Plugins/x86_64/UnityOpenXR.dll` | Unity OpenXR Plugin native library 1.4.2, unmodified | Unity Package Distribution License ([com.unity.xr.openxr-LICENSE.md](com.unity.xr.openxr-LICENSE.md)) | Unity package `com.unity.xr.openxr` 1.4.2 |
| `NSGP_Data/Plugins/x86_64/openxr_loader.dll` | Khronos OpenXR loader 1.0.20, unmodified, as included in the Unity OpenXR Plugin | Apache License 2.0 ([OpenXR-SDK-Apache-2.0.txt](OpenXR-SDK-Apache-2.0.txt), [com.unity.xr.openxr-Third-Party-Notices.md](com.unity.xr.openxr-Third-Party-Notices.md)) | <https://github.com/KhronosGroup/OpenXR-SDK-Source/releases/tag/release-1.0.20> |
| `NSGP_Data/UnitySubsystems/UnityOpenXR/UnitySubsystemsManifest.json` | Subsystem manifest from the Unity OpenXR Plugin | Unity Package Distribution License ([com.unity.xr.openxr-LICENSE.md](com.unity.xr.openxr-LICENSE.md)) | Unity package `com.unity.xr.openxr` 1.4.2 |

The license files in this folder are copies of the ones shipped with those packages and projects. The Unity licenses themselves are published at <https://unity.com/legal/licenses/unity-companion-license> and <https://unity.com/legal/licenses/unity-package-distribution-license>.

These components are not part of New Star GP or of NSGPVR's own code, and their authors don't endorse this mod.
