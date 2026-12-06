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
$cfgFile = Join-Path $GameDir 'BepInEx\config\local.nsgp.vr.cfg'
function Cfg-Value([string]$Section, [string]$Key) {
    $in = $false
    foreach ($l in Get-Content $cfgFile) {
        if ($l -match '^\[(.+)\]') { $in = $Matches[1] -eq $Section; continue }
        if ($in -and $l -match "^$Key = (.*)$") { return $Matches[1].Trim() }
    }
}
Send-Cmd 'menu open'; Start-Sleep 1
Check ((Get-State).settingsOpen) 'settings menu opens'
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
Send-Cmd 'menu close'; Start-Sleep 1
Check (-not (Get-State).settingsOpen) 'settings menu closes'

Head '0,0,0' 'yaw=30 pitch=-15'; Start-Sleep -Milliseconds 400; Dump-Eyes 'look-left' | Out-Null
Head '0,0,0' 'yaw=-30 pitch=-15'; Start-Sleep -Milliseconds 400; Dump-Eyes 'look-right' | Out-Null
Invoke-VrMod xr head reset | Out-Null
Stop-Process -Name NSGP -Force
Finish
