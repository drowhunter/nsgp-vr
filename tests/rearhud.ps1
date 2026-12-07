# Rear-view mirror (own car hidden, a car close behind shows) and the HUD panel's default place, under xrsim.
# Hot Lap has no other cars, so a lifeless copy of the player car (test hook "ghostcar") is parked behind it.
# Pictures: build\test\<run>\rear_*.png (as the camera sees them, not flipped) and eye dumps.
# Quits before a lap can finish (Hot Lap times go to Steam leaderboards).
param([switch]$NoLaunch)
. (Join-Path $PSScriptRoot 'common.ps1')

function Until([scriptblock]$Cond, [double]$Seconds = 6) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) { $st = Get-State; if ($st -and (& $Cond $st)) { return $st }; Start-Sleep -Milliseconds 250 }
    return Get-State
}

if (!$NoLaunch) { Enter-HotLap }
Wait-State { param($s) $s.mode -eq 'Race' } 60 'Race view' | Out-Null
Invoke-VrMod xr head reset | Out-Null
Send-Cmd 'followcfg 4'; Send-Cmd 'wingcheck'; Start-Sleep 2
Invoke-VrMod game focus | Out-Null

# HUD panel: smaller and higher by default, clear of the side mirrors. A config file still on the old
# defaults (2.0 m wide, 0.15 m below eye level) is moved once.
$cfgFile = Join-Path $GameDir 'BepInEx\config\local.nsgp.vr.cfg'
$hud = ((Get-Content $cfgFile -Raw) -split '\[HUD\]')[1].Split('[')[0]
$w = [regex]::Match($hud, '(?m)^Width = (.*)$').Groups[1].Value.Trim(); $h = [regex]::Match($hud, '(?m)^Height = (.*)$').Groups[1].Value.Trim()
Check ($w -ne '2' -or $h -ne '-0.15') "HUD panel not on the old defaults (width $w, height $h)"
Dump-Eyes 'hud' | Out-Null

# Own car: hidden from the rear camera (on many car models the rear wing reaches further back than the
# chassis, and floated in the mirror when a near plane at the tail did the hiding).
Send-Cmd "rearshot $(Join-Path $RunDir 'rear_own_hidden.png')"; Start-Sleep 1
Send-Cmd 'showown on'; Start-Sleep 1
Send-Cmd "rearshot $(Join-Path $RunDir 'rear_own_shown.png')"; Start-Sleep 1
Send-Cmd 'showown off'; Start-Sleep 1
Send-Cmd 'ghostcar 1.0'; Start-Sleep 1
Send-Cmd "rearshot $(Join-Path $RunDir 'rear_behind.png')"; Start-Sleep 1
Send-Cmd 'ghostcar off'; Start-Sleep 1
Send-Cmd "rearshot $(Join-Path $RunDir 'rear_empty.png')"; Start-Sleep 1
$p = @{}; foreach ($n in 'own_hidden','own_shown','behind','empty') { $p[$n] = Join-Path $RunDir "rear_$n.png" }
if (@($p.Values | Where-Object { -not (Test-Path $_) }).Count -eq 0) {
    $own = [double](Compare-Img $p.own_shown $p.own_hidden)
    $behind = [double](Compare-Img $p.behind $p.empty)
    Check ($own -gt 10) "own car hidden from the rear view (shown vs hidden diff $own)"
    Check ($behind -gt 3) "a car 1 m behind shows in the rear view (diff to no car $behind)"
} else { Check $false 'rear-view pictures saved' }
$log = Join-Path $GameDir 'BepInEx\LogOutput.log'
$past = @(Select-String -Path $log -Pattern 'wingcheck .*Car_RearWing \S+ \((0\.[2-9]\d) past\)' | ForEach-Object { $_.Matches[0].Groups[1].Value })
Write-Host "car models whose rear wing reaches 0.2 m or more past the chassis tail: $($past.Count)"

Stop-Process -Name NSGP -Force -ErrorAction SilentlyContinue
Finish
