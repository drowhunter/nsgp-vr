# New Star GP VR (NSGPVR)

BepInEx 5 plugin that adds OpenXR VR to New Star GP (Unity 2022.3, Mono, D3D11).

- **Menus, management, intro and podium cameras, pause:** a virtual screen in front of you, showing the game window.
- **In a race (FollowCam):** a full 6DOF stereo view that rides with the race camera, yaw only by default. Every camera config works: chase cameras, onboard and TV.
- **Race HUD:** a floating panel in front of the seat.

The desktop window keeps showing the normal flat game.

## Bundled mods

The release bundle also carries two other New Star GP mods. See their own pages to learn how to set them up and use them:

- **NsgpWheel**: DirectInput steering wheels, pedals, shifters and force feedback (F1 opens its setup). <https://github.com/drowhunter/nsgp-ffb>
- **New Star GP Telemetry Mod**: sends live car telemetry over UDP for motion rigs and other telemetry apps. <https://github.com/Unity-Telemetry-Mods/NewStarGP-TelemetryMod>

## Install

- **Setup (`NSGPVR_Bundle_<version>_Setup.exe`):** exit the game and run it. It finds New Star GP in your Steam libraries (or browse to the folder with `NSGP.exe`), then lets you untick any of the three mods; at least one must stay selected. It installs BepInEx 5.4.23.2 if the game doesn't have it yet, and reuses an existing BepInEx 5.
- **ZIP (`NSGPVR_Bundle_<version>.zip`):** extract it into the game folder, next to `NSGP.exe`. It installs BepInEx and all three mods.

## Third-party components

NSGPVR ships Unity's OpenXR support, which New Star GP doesn't include. These files are not NSGPVR's own code. Their licenses are installed in `BepInEx/plugins/NSGPVR/licenses/`, and [licenses/THIRD-PARTY.md](licenses/THIRD-PARTY.md) lists each file with its license and source.

- `Uuvr.XR.Management.dll` and `Uuvr.XR.OpenXR.dll`: Unity XR Management 4.0.1 and the Unity OpenXR Plugin 1.4.2 (Unity Companion License), recompiled by [uuvr](https://github.com/drowhunter/uuvr), a fork of [Raicuparta/uuvr](https://github.com/Raicuparta/uuvr) (GPL-3.0).
- `NSGP_Data/Plugins/x86_64/UnityOpenXR.dll` and `NSGP_Data/UnitySubsystems/UnityOpenXR/UnitySubsystemsManifest.json`: from the Unity OpenXR Plugin 1.4.2 (Unity Package Distribution License).
- `NSGP_Data/Plugins/x86_64/openxr_loader.dll`: the [Khronos OpenXR loader](https://github.com/KhronosGroup/OpenXR-SDK-Source) 1.0.20 (Apache-2.0).

BepInEx and its own components keep their licenses. The installer puts them in `BepInEx/licenses/` when it installs BepInEx.

## How it works

The game ships without XR, so the plugin starts Unity's own OpenXR plugin at runtime. It uses XR Management and OpenXR, recompiled by [uuvr](https://github.com/drowhunter/uuvr) (GPL-3, see [Third-party components](#third-party-components)). The plugin owns one stereo camera:

- **Screen mode:** the camera sits in an empty space and looks at a panel. Each frame a command buffer copies the window's back buffer onto that panel. Unity limits that copy to the eye texture's size, so when the window is wider or taller than one eye's picture (a 4K window on many headsets) the mod uses `ScreenCapture` instead.
- **Race mode** (`TWK.CameraState == "Race"`, FollowCam active, not paused): the camera is placed at the FollowCam position with its yaw, and the head pose moves it in 6DOF. It copies the game camera's culling mask, clear flags and clip planes. The game camera itself is untouched, and nothing in `FollowCam` is patched, so it coexists with NsgpWheel's camera transpiler.
- **Flat game cameras:** every game camera is forced to `stereoTargetEye = None`, with its aspect reset. Otherwise Unity hands the eye texture's size and FOV to the game's layout code, which squashes the UI.
- **HUD:** these canvases are switched to a flat capture camera that renders into a transparent texture: the racing context's Screen Space Overlay canvases, its pit minigame canvases, and RaceMenus hints such as the quick start prompt. A second stereo camera draws that texture after the scene. Everything is restored when the race view ends.
- **Race menus:** full-screen menus that open while the race camera is still live (results, finance, leaderboards, interstitials) switch the headset to the virtual screen.
- **Pit stop:** the view stays in the car. The game cuts to the garage behind a full-screen wipe, so the headset fades to black until the car has been moved to its garage. You then see it drive in from the cockpit. The VR eye uses the pit camera's layers plus the sky dome, and sits at the seat position learned while racing (the game's camera drifts ahead of the car in the pits). The minigame UI goes on the HUD panel, including the 3D tyre and part icons, slid so it sits straight ahead. Leaving the pits blinks over the teleport to the pit exit.
- **Side mirrors:** the mod finds the two mirror glasses on the player car's chassis mesh: flat faces wider than tall beside the cockpit, turned back towards the driver's head (straight back, or angled in by up to about 30° on the 2000s, 2010s and 2020s cars). Glass angled in more than 13° is aimed as if it were angled 13°, so the Outward setting means the same on every car. Each gets a camera at the head's reflection in the glass. It looks along the reflected ray through the glass centre, levelled to the horizon (the glass is below eye level), turned outward, and with a wide field of view (a flat glass this size mostly shows the car's own sidepod). The picture is drawn on the glass, seen only by the VR eye, and rendered only from the cockpit.
- **Helmet:** whenever the race camera config hides the driver (onboard), the helmet is hidden from the VR eye only, including in the pits where the game shows it again.

- **Rear-view mirror:** a panel above the HUD. A camera above the seat looks straight back, and the picture is shown flipped like a mirror. Your own car is hidden from that camera while it draws, so none of its bodywork shows (on many car models the rear wing reaches up to 0.4 m behind the chassis, and a near plane at the tail left it floating in the mirror). It is hidden in the pits.
- **HUD clear of the side mirrors:** the HUD panel is 1.6 m wide with its centre 0.1 m above eye level by default, so its bottom corners stay clear of the side mirrors in the cockpit view (the old 2.0 m at 0.15 m below eye level covered them). A config file still on the old defaults is moved once (`General.LayoutVersion`); other values are left alone.
- **Settings menu:** F3, or clicking both sticks of an Xbox pad, opens a panel in front of you, in the virtual screen and in the race view. Its sections are tabs (Mirrors, Rear view, HUD, Race view, Screen, Menu): LB/RB ([ and ], Tab, PageUp/PageDown, numpad 9/3) switch tabs, and so does Left/Right on the tab row, one step above the first setting. The Menu tab binds any key, pad or wheel button to the previous and next tab. Up/Down (numpad 8/2, D-pad) pick a setting, Left/Right (numpad 4/6, D-pad) change it (hold to repeat), Enter or A toggles, Backspace or X resets to the default, B closes. Buttons mapped in NsgpWheel's setup (D-pad, A, B, X, LB, RB, both stick clicks) work the menu from the wheel. The pad is read through XInput, so it works whatever the game does with it; while the menu is open the game sees player 1's pad and keys as released, so LB/RB do not change the camera and the car coasts. It covers the side mirrors, rear-view mirror, HUD, race view and virtual screen. The Mirrors tab also has four bindable buttons (tilt up, tilt down, turn outward, turn inward), each moving both side mirrors 1° per press and repeating while held: select one, press A or Enter, then press any key, Xbox pad button, joystick button, or (with NsgpWheel installed) any wheel or button-box button. Esc cancels, X or Backspace clears it. Changes apply at once and are saved to the config file.
- **Pad stays the input:** while player 1 has a pad, nudging the mouse or pressing one of the mod's keys (F2, F3, F4, or a key bound to the mirrors) no longer switches the game (or NsgpWheel, if installed) to keyboard button prompts and keyboard input. A mouse click or any other key still does. `General.PadPrompts = false` restores the game's behaviour.
- **No surprise quit:** pressing Back (B, Escape) on the title screen quits the game to desktop. The first press now only shows "Press B again to quit to desktop"; only a second press within 3 seconds quits. A Quit picked in a menu works as before. `General.ConfirmQuit = false` turns this off.
- **Mouse cursor on the virtual screen:** in pad or wheel mode the game hides its own pointer, so the mod draws an arrow at the game's pointer position for 5 seconds after the mouse moves. A click switches the game to its own pointer, and the mod's arrow hides. `VirtualScreen.MouseCursor` (also on the menu's Screen tab) turns it off.

## Keys (BepInEx/config/local.nsgp.vr.cfg)

| Key | Action |
|---|---|
| F3, or both sticks clicked | Settings menu |
| F2 | Recenter |
| F4 | Race view: 6DOF / virtual screen (during a race only) |

F1 opens NsgpWheel's setup. The mods stay off F6-F11, which OpenXR tools such as OFXR-Bridge use for their own shortcuts and take first. A config file still on the old defaults (F7 menu, F12 recenter, F9 race view) is moved to the new keys once; keys you changed are kept. The camera and canvas dump (`Debug.DumpKey`) has no key by default.

The config file also holds screen distance and size, HUD distance, size and tilt, seat offsets, world scale, render scale, pitch-follow, position smoothing, the side mirrors (on/off, resolution, field of view, outward angle, tilt) and the rear-view mirror (on/off, width, height above the HUD, field of view, tilt, resolution).

## Build and deploy

```powershell
./build.ps1 -Deploy
```

The build compiles against `..\New Star GP\release\NSGP_Data\Managed`. On the first build it compiles the uuvr XR assemblies into `lib\xr`. It packages these files:

- `BepInEx\plugins\NSGPVR\` (plugin and XR assemblies)
- `NSGP_Data\Plugins\x86_64\UnityOpenXR.dll` and `openxr_loader.dll`
- `NSGP_Data\UnitySubsystems\UnityOpenXR\UnitySubsystemsManifest.json`

Deploy never overwrites an existing BepInEx loader file that differs.

### Release bundle

```powershell
git submodule update --init
./build_installer.ps1
```

The other mods are git submodules in `external/`: `nsgp-ffb` (NsgpWheel), `NewStarGP-TelemetryMod`, and the telemetry mod's build dependencies `SharedLib` and `telemetry-lib`. `build_installer.ps1` builds all three plugins (NsgpWheel needs CMake and the MSVC tools for its native DirectInput bridge) and writes into `build\`:

- `NSGPVR_Bundle_<version>.zip`: a game-folder tree with BepInEx 5.4.23.2 and all three plugins.
- `NSGPVR_Bundle_<version>_Setup.exe`: Inno Setup 6 installer (`ISCC.exe` on `PATH`) from `installer\setup.iss`, with a checkbox per mod. `-NoSetup` skips it.

It requires the pinned BepInEx 5.4.23.2 x64 ZIP (`-Loader`).

## Automated tests (no headset, no hands)

The tests use the vr-mod toolkit (`D:\Modding\vr-mod`):

- **xrsim** is the headless OpenXR runtime. The game is launched with `XR_RUNTIME_JSON` pointing at it. Lucid and OBS Mirror API layers are disabled for that process.
- **ViGEm** provides a virtual Xbox pad that drives the menus and the car.
- **Mod test hooks:**
  - `BepInEx\nsgpvr_state.json` holds the state, updated once a second.
  - `BepInEx\nsgpvr_cmd.txt` takes commands: `shot <png>`, `dump`, `recenter`, `race on|off`, `hud on|off`, `followcfg N`, `eye on|off`, `capture on|off`, `pitview on|off`, `helmet on|off`, `hidehelmet on|off`, `uiobj <path> on|off`, `pitstop` (the game's own pit stop, as the pit lane trigger runs it), `leavepit`, `tree <path> [depth]` (hierarchy with layers, renderers and cameras), `sky`, `carobj <file.obj>` (player chassis mesh and textures), `test` (no-op), `mirrorshot <prefix>` (each mirror's picture as PNG), `mirrorscan [folder]` (runs the side mirror search on every car model and logs the result next to the pre-1.0 search's; with a folder, also writes each chassis as OBJ), `menu open|close|select <label>|change <n>|activate|reset`.
  - The first command of a session marks it as a test run. The mod then blocks the game's leaderboard upload (`LeaderboardImpl.RecordTime`) until the game quits.

```powershell
./tests/smoke.ps1
```

```powershell
./tests/menu.ps1
```

```powershell
./tests/race.ps1
```

```powershell
./tests/inrace.ps1
```

```powershell
./tests/mirrors.ps1
```

```powershell
./tests/rearhud.ps1
```

- `smoke.ps1` checks that OpenXR started, the head is tracked, the mode is Screen, and the virtual screen shows the window.
- `menu.ps1` checks that the whole window reaches the virtual screen when it is larger than the eyes (`-Eye 1200x1800`), and moving around the settings menu with Tab, [ and ], the arrow keys, the D-pad and a bound button.
- `race.ps1` goes title → Hot Lap → race, then checks:
  - stereo eyes
  - head-move parallax
  - the view following the car
  - HUD canvases redirected and restored
  - all 7 camera configs
  - pause → Screen and resume → Race

- `mirrors.ps1` checks both side mirrors and the rear-view mirror render in the cockpit view, and that the settings menu opens (by command and by clicking both sticks of the virtual pad), saves a change and turns the mirrors off and on (putting every setting back). It also checks that moving the mouse and pressing F2 keep the pad's button prompts. It saves the side mirror pictures (`mirror_0.png` is the left mirror as its camera sees it; the glass shows it mirrored).
- `rearhud.ps1` checks, in the cockpit view:
  - your own car is hidden from the rear-view camera (test hook `showown`), and a car parked 1 m behind shows (test hook `ghostcar`, a copy of your car's meshes; Hot Lap has no other cars)
  - the HUD panel is not left on the old default size and height
  - it logs, for every car model in the game, which parts reach further back than the chassis tail (`wingcheck`)
- `inrace.ps1` checks:
  - the loading screen on the virtual screen
  - a hint on the HUD panel
  - a race menu switching to the virtual screen and back
  - both side mirrors rendering
  - a real pit stop: fade over the cut, the cockpit in the garage, the minigame UI on the panel, the helmet hidden from the VR eye
  - leaving the pits, back to the race view

  Both race tests quit before a lap can finish, because Hot Lap times post to Steam leaderboards. Artifacts (eye dumps, screenshots) go to `build\test\<run>\`.

xrsim needed two additions for Unity's OpenXR plugin: `XR_KHR_win32_convert_performance_counter_time` and `xrGetViewConfigurationProperties`. Both are in `vr-mod\tools\xrsim\xrsim.cpp`.


