# Side mirrors under xrsim: both render in the cockpit view, and their pictures are saved for review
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
Head '0,0,0' 'yaw=30 pitch=-15'; Start-Sleep -Milliseconds 400; Dump-Eyes 'look-left' | Out-Null
Head '0,0,0' 'yaw=-30 pitch=-15'; Start-Sleep -Milliseconds 400; Dump-Eyes 'look-right' | Out-Null
Invoke-VrMod xr head reset | Out-Null
Stop-Process -Name NSGP -Force
Finish
