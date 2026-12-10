# Side mirrors, the rear-view mirror and the settings menu under xrsim. Side mirror pictures are saved for review
# (build\test\<run>\mirror_0.png is the left mirror, as the camera sees it; the glass shows it mirrored).
# Quits before a lap can finish (Hot Lap times go to Steam leaderboards).
param([switch]$NoLaunch)
. (Join-Path $PSScriptRoot 'common.ps1')

if (!$NoLaunch) { Enter-HotLap }
Wait-State { param($s) $s.mode -eq 'Race' } 60 'Race view' | Out-Null
Invoke-VrMod xr head reset | Out-Null
Send-Cmd 'followcfg 4'; Start-Sleep 1
Pad trigger rt 0.5; Start-Sleep 4; Pad reset
$s = Get-State
Check ($s.mirrors -eq 2) "both side mirrors render in the cockpit view ($($s.mirrors))"
$prefix = Join-Path $RunDir 'mirror'
Send-Cmd "mirrorshot $prefix"; Start-Sleep 1.5
foreach ($i in 0, 1) {
    $f = "${prefix}_$i.png"
    $ok = Test-Path $f
    $std = if ($ok) { (Img-Stats $f).Split(' ')[1] } else { 0 }
    Check ($ok -and [double]$std -gt 10) "mirror $i picture has content (std $std)"
}
Check ($s.rearView) 'rear-view mirror shows above the HUD'
Dump-Eyes 'rearview' | Out-Null

# Settings menu: opens in the race view, changes apply live and are saved; the toggles turn the
# mirrors off and on again. Every change is put back.
# The state file is written once a second: poll for the expected value instead of a fixed sleep.
function Until([scriptblock]$Cond) {
    $deadline = (Get-Date).AddSeconds(4)
    while ((Get-Date) -lt $deadline) { $st = Get-State; if ($st -and (& $Cond $st)) { return $true }; Start-Sleep -Milliseconds 250 }
    return $false
}
$cfgFile = Join-Path $GameDir 'BepInEx\config\local.nsgp.vr.cfg'
function Cfg-Value([string]$Section, [string]$Key) {
    $in = $false
    foreach ($l in Get-Content $cfgFile) {
        if ($l -match '^\[(.+)\]') { $in = $Matches[1] -eq $Section; continue }
        if ($in -and $l -match "^$Key = (.*)$") { return $Matches[1].Trim() }
    }
}
Send-Cmd 'menu open'
Check (Until { param($s) $s.settingsOpen }) 'settings menu opens'
Dump-Eyes 'menu' | Out-Null
$was = [double](Cfg-Value 'Mirrors' 'Outward')
Send-Cmd 'menu select Turned outward'; Send-Cmd 'menu change 5'; Start-Sleep 1
$now = [double](Cfg-Value 'Mirrors' 'Outward')
Check ($now -eq $was + 5) "changing a setting saves it ($was -> $now)"
Send-Cmd 'menu change -5'
Send-Cmd 'menu select Side mirrors'; Send-Cmd 'menu activate'
Send-Cmd 'menu select Rear-view mirror'; Send-Cmd 'menu activate'; Start-Sleep 2
$s = Get-State
Check ($s.mirrors -eq 0 -and -not $s.rearView) "toggles turn the mirrors off (side $($s.mirrors), rear $($s.rearView))"
Send-Cmd 'menu select Side mirrors'; Send-Cmd 'menu activate'
Send-Cmd 'menu select Rear-view mirror'; Send-Cmd 'menu activate'; Start-Sleep 2
$s = Get-State
Check ($s.mirrors -eq 2 -and $s.rearView) 'and back on'
Check ([double](Cfg-Value 'Mirrors' 'Outward') -eq $was) 'settings put back'
Send-Cmd 'menu close'
Check (Until { param($s) -not $s.settingsOpen }) 'settings menu closes'

# Xbox pad: both sticks clicked open it, the D-pad changes the selected setting (still the rear-view
# mirror toggle), B closes it.
Pad hold LS; Pad hold RS; Start-Sleep -Milliseconds 300; Pad release LS; Pad release RS
Check (Until { param($s) $s.settingsOpen }) 'clicking both sticks opens the settings menu'
Check ((Get-State).settingsTab -eq 'Rear view') "opens on the tab last used ($((Get-State).settingsTab))"
Pad tap RIGHT
Check (Until { param($s) -not $s.rearView }) 'D-pad changes a setting (rear-view mirror off)'
Pad tap LEFT
Check (Until { param($s) $s.rearView }) 'and back (rear-view mirror on)'
$cam = (Get-State).followConfig
Pad tap RB
Check (Until { param($s) $s.settingsTab -eq 'HUD' }) 'RB moves to the next tab (HUD)'
Check ((Get-State).followConfig -eq $cam) "the game does not see the pad while the menu is open (camera $cam -> $((Get-State).followConfig))"
Pad tap LB; Pad tap LB
Check (Until { param($s) $s.settingsTab -eq 'Mirrors' }) 'LB moves back (Mirrors)'
Add-Type -Namespace W -Name K -MemberDefinition '[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, System.UIntPtr extra);'
function Key([byte]$Vk) { Invoke-VrMod game focus | Out-Null; [W.K]::keybd_event($Vk, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 80; [W.K]::keybd_event($Vk, 0, 2, [UIntPtr]::Zero) }
Key 0xDD   # ]
Check (Until { param($s) $s.settingsTab -eq 'Rear view' }) '] moves to the next tab (Rear view)'
Key 0xDB   # [
Check (Until { param($s) $s.settingsTab -eq 'Mirrors' }) '[ moves back (Mirrors)'
Dump-Eyes 'menu-tab' | Out-Null
Send-Cmd 'menu select Rear-view mirror'
Pad tap B
Check (Until { param($s) -not $s.settingsOpen }) 'B closes the settings menu'
Pad hold LS; Pad hold RS; Start-Sleep -Milliseconds 300; Pad release LS; Pad release RS
Check (Until { param($s) $s.settingsOpen }) 'both sticks open it again'
Pad hold LS; Pad hold RS; Start-Sleep -Milliseconds 300; Pad release LS; Pad release RS
Check (Until { param($s) -not $s.settingsOpen }) 'and both sticks close it'

# Button prompts stay on the pad's icons when the mouse is nudged or a mod hotkey (F2 recenter) is
# pressed, as happens with the headset on.
Add-Type -Namespace W -Name U -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, System.UIntPtr extra);
'@
Invoke-VrMod game focus | Out-Null
Pad trigger rt 0.3; Start-Sleep -Milliseconds 300; Pad reset
Check (Until { param($s) $s.padPrompts }) 'pad in use: controller prompts'
foreach ($i in 1..10) { [W.U]::SetCursorPos(400 + $i * 15, 300 + $i * 7) | Out-Null; Start-Sleep -Milliseconds 50 }
[W.U]::keybd_event(0x71, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 80; [W.U]::keybd_event(0x71, 0, 2, [UIntPtr]::Zero)
Start-Sleep 1.5
Check ((Get-State).padPrompts) 'mouse movement and F2 keep the controller prompts'

# Bindable mirror buttons: bind Y to "turn outward" by pressing it, then Y turns the mirrors outward by a
# degree (held, it repeats). The binding and the angle are put back.
$out = [double](Cfg-Value 'Mirrors' 'Outward')
Send-Cmd 'menu open'; Send-Cmd 'menu select Button: turn outward'; Send-Cmd 'menu activate'
Check (Until { param($s) $s.binding }) 'A binding waits for a key or button'
Pad tap Y
Check (Until { param($s) (Cfg-Value 'Mirrors' 'OutwardButton') -eq 'Pad:Y' }) "pressing Y binds it ($(Cfg-Value 'Mirrors' 'OutwardButton'))"
Send-Cmd 'menu close'
Until { param($s) -not $s.settingsOpen -and -not $s.binding } | Out-Null
Pad tap Y
Check (Until { param($s) [double](Cfg-Value 'Mirrors' 'Outward') -eq [Math]::Min(60, [Math]::Round($out) + 1) }) "Y turns the mirrors outward ($out -> $(Cfg-Value 'Mirrors' 'Outward'))"
Send-Cmd 'menu open'; Send-Cmd 'menu select Button: turn outward'; Send-Cmd 'menu reset'
Send-Cmd 'menu select Turned outward'; Send-Cmd 'menu change -1'; Send-Cmd 'menu close'
Check (Until { param($s) (Cfg-Value 'Mirrors' 'OutwardButton') -eq '' }) 'the binding clears'
Check (Until { param($s) [double](Cfg-Value 'Mirrors' 'Outward') -eq $out }) "and the angle is put back ($(Cfg-Value 'Mirrors' 'Outward'))"

Head '0,0,0' 'yaw=30 pitch=-15'; Start-Sleep -Milliseconds 400; Dump-Eyes 'look-left' | Out-Null
Head '0,0,0' 'yaw=-30 pitch=-15'; Start-Sleep -Milliseconds 400; Dump-Eyes 'look-right' | Out-Null
Invoke-VrMod xr head reset | Out-Null
Stop-Process -Name NSGP -Force
Finish
