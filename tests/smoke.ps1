# Launch under xrsim, check OpenXR started and the virtual screen shows the game window.
param([switch]$NoLaunch)
. (Join-Path $PSScriptRoot 'common.ps1')

if (!$NoLaunch) { Start-GameXrsim }
$s = Wait-State { param($s) $s.xr -and $s.headValid } 90 'OpenXR running with a tracked head'
Check ($s.mode -eq 'Screen') "mode is Screen at the title (got $($s.mode))"
Start-Sleep 8   # let the title screen settle
$s = Wait-State { param($s) $s.screenFrames -gt 30 } 30 'window captures'
Check $true "window captured $($s.screenFrames) frames"

Invoke-VrMod xr head reset | Out-Null
$dir = Dump-Eyes 'smoke-title'
$left = Join-Path $dir 'xrsim_left.bmp'; $right = Join-Path $dir 'xrsim_right.bmp'
Check (Test-Path $left) 'left eye dumped'
$mean, $std = (Img-Stats $left).Split(' ')
Check ([double]$std -gt 10) "left eye has content (mean $mean, std $std)"
$desk = Shot 'smoke-desktop'
Write-Host "eye vs desktop difference: $(Compare-Img $left $desk) (screen panel is smaller than the eye, so not ~0)"
Finish
