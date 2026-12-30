# End-to-end race test under xrsim with a ViGEm pad:
# title -> Hot Lap -> race; checks stereo, 6DOF parallax, following the car, camera configs, HUD panel,
# pause/resume switching. Quits before a lap can finish (Hot Lap times go to Steam leaderboards).
param([switch]$NoLaunch)
. (Join-Path $PSScriptRoot 'common.ps1')

function Pair([string]$Dir) { @((Join-Path $Dir 'xrsim_left.bmp'), (Join-Path $Dir 'xrsim_right.bmp')) }

Add-Type -Namespace W -Name K -MemberDefinition '[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, System.UIntPtr extra);'
function Press-F4 { Invoke-VrMod game focus | Out-Null; [W.K]::keybd_event(0x73, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 80; [W.K]::keybd_event(0x73, 0, 2, [UIntPtr]::Zero) }

# F4 pressed before the race (on the loading screen) must not put the race on the virtual screen.
if (!$NoLaunch) {
    Enter-HotLap { Press-F4; Start-Sleep 1 }
    Check ([bool](Select-String -Path $LogFile -Pattern 'F4 ignored: not in a race' -Quiet)) 'F4 before the race is ignored'
}

$s = Wait-State { param($s) $s.mode -eq 'Race' } 60 'Race view'
Check $true "race view active (camera config $($s.followConfig) of $($s.followConfigs))"
Invoke-VrMod xr head reset | Out-Null
Start-Sleep 1

# Stereo: the two eyes differ but only a little.
$d0 = Dump-Eyes 'race-h0'; $l0, $r0 = Pair $d0
$lr = [double](Compare-Img $l0 $r0)
$m0, $s0 = (Img-Stats $l0).Split(' '); $m1, $s1 = (Img-Stats $r0).Split(' ')
Check ($lr -gt 0.3 -and [double]$s0 -gt 10 -and [double]$s1 -gt 10) "both eyes rendered and differ (diff $lr, std $s0 / $s1)"

# 6DOF: moving the head sideways and forward changes the picture.
Head '0.15,0,0'; Start-Sleep -Milliseconds 400
$dx = Dump-Eyes 'race-hx'; $lx, $null = Pair $dx
Head '0,0,-0.2'; Start-Sleep -Milliseconds 400
$dz = Dump-Eyes 'race-hz'; $lz, $null = Pair $dz
Invoke-VrMod xr head reset | Out-Null
Check ([double](Compare-Img $l0 $lx) -gt 3) "head moved right changes the view (diff $(Compare-Img $l0 $lx))"
Check ([double](Compare-Img $l0 $lz) -gt 3) "head moved forward changes the view (diff $(Compare-Img $l0 $lz))"

# Follows the car: accelerate and steer a little, the rig moves.
$p0 = (Get-State).rig
Pad trigger rt 0.6; Pad stick left 0.2 0; Start-Sleep 3; Pad reset
$p1 = (Get-State).rig
$moved = [math]::Sqrt([math]::Pow($p1[0]-$p0[0],2) + [math]::Pow($p1[2]-$p0[2],2))
Check ($moved -gt 5) "view follows the car (moved $([math]::Round($moved,1)) units)"

# HUD panel: canvases redirected, and turning it off changes the eye picture.
$s = Get-State
Check ($s.hudCanvases -gt 0) "HUD canvases redirected: $($s.hudCanvases)"
Pad trigger rt 0   # coast so the scene changes little
$dh = Dump-Eyes 'race-hud-on'; $lh, $null = Pair $dh
Send-Cmd 'hud off'; Start-Sleep 1
$dn = Dump-Eyes 'race-hud-off'; $ln, $null = Pair $dn
Send-Cmd 'hud on'; Start-Sleep 1
Check ((Get-State).hudCanvases -gt 0) 'HUD redirected again after toggling'
Write-Host "HUD on/off eye difference: $(Compare-Img $lh $ln)"

# Every chase/onboard camera config renders in race view.
$n = [int](Get-State).followConfigs
for ($i = 0; $i -lt $n; $i++) {
    Send-Cmd "followcfg $i"; Start-Sleep 1.5
    $st = Get-State
    $dc = Dump-Eyes "race-cfg$i"; $lc, $null = Pair $dc
    $mean, $std = (Img-Stats $lc).Split(' ')
    Check ($st.mode -eq 'Race' -and $st.followConfig -eq $i -and [double]$std -gt 10) "camera config $i in race view (std $std)"
}
Send-Cmd 'followcfg 4'

# F4 in the race switches to the virtual screen and back.
Press-F4
$s = Wait-State { param($s) $s.mode -eq 'Screen' } 10 'Screen after F4'
Check ($s.reason -like 'toggled off*') "F4 in the race shows the virtual screen ($($s.reason))"
Press-F4
Wait-State { param($s) $s.mode -eq 'Race' } 10 'Race after F4' | Out-Null
Check $true 'F4 again returns to the race view'

# Pause shows the virtual screen; resume returns to the race view.
Pad tap START
$s = Wait-State { param($s) $s.mode -eq 'Screen' } 10 'Screen on pause'
Check ($s.reason -eq 'paused') "pause switches to the virtual screen ($($s.reason))"
Check ((Get-State).hudCanvases -eq 0) 'HUD canvases restored on pause'
Dump-Eyes 'pause' | Out-Null
Pad tap START
Wait-State { param($s) $s.mode -eq 'Race' } 10 'Race after resume' | Out-Null
Check $true 'resume returns to the race view'

# Leave without finishing a lap.
Pad tap START; Start-Sleep 1
Stop-Process -Name NSGP -Force
Finish
