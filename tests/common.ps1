# Shared helpers for the automated tests: game under xrsim, driven by a ViGEm pad.
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot
$GameDir = (Resolve-Path (Join-Path $Root '..\New Star GP\release')).Path
$VrMod = 'D:\Modding\vr-mod\scripts\vrmod.py'
$StateFile = Join-Path $GameDir 'BepInEx\nsgpvr_state.json'
$LogFile = Join-Path $GameDir 'BepInEx\LogOutput.log'
$RunDir = Join-Path $Root ("build\test\" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Force $RunDir | Out-Null

function Invoke-VrMod { Push-Location $Root; try { python $VrMod @args } finally { Pop-Location } }

function Start-GameXrsim {
    if (Get-Process NSGP -ErrorAction SilentlyContinue) { Stop-Process -Name NSGP -Force; Start-Sleep 2 }
    Remove-Item $StateFile -ErrorAction SilentlyContinue
    # Implicit API layers on this machine would change what the game sees; keep them out of tests.
    $env:DISABLE_XR_APILAYER_LUCID_quad_views_foveated = '1'
    $env:DISABLE_XR_APILAYER_NOVENDOR_OBSMirror = '1'
    Invoke-VrMod game launch | Out-Host
}

function Get-State { if (Test-Path $StateFile) { try { Get-Content $StateFile -Raw | ConvertFrom-Json } catch { $null } } }

# Wait until a scriptblock over the state returns true.
function Wait-State([scriptblock]$Cond, [int]$Timeout = 60, [string]$What = 'condition') {
    $deadline = (Get-Date).AddSeconds($Timeout)
    while ((Get-Date) -lt $deadline) {
        $s = Get-State
        if ($s -and (& $Cond $s)) { return $s }
        Start-Sleep -Milliseconds 500
    }
    throw "timed out waiting for $What; last state: $(Get-Content $StateFile -Raw -ErrorAction SilentlyContinue)"
}

# The game reads and deletes the file while running, so a write can collide with it; try again then.
function Send-Cmd([string]$Line) {
    for ($i = 0; ; $i++) {
        try { Add-Content -LiteralPath (Join-Path $GameDir 'BepInEx\nsgpvr_cmd.txt') -Value $Line -ErrorAction Stop; return }
        catch { if ($i -ge 20) { throw }; Start-Sleep -Milliseconds 50 }
    }
}

# Screenshot of the game window taken by the mod itself (exact pixels, any DPI / monitor layout).
function Shot([string]$Name) {
    $p = Join-Path $RunDir "$Name.png"
    Remove-Item $p -ErrorAction SilentlyContinue
    Send-Cmd "shot $p"
    $deadline = (Get-Date).AddSeconds(10)
    while (!(Test-Path $p) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 200 }
    Start-Sleep -Milliseconds 300
    return $p
}

# xrsim eye dump; returns the folder holding xrsim_left.bmp / xrsim_right.bmp.
function Dump-Eyes([string]$Name) {
    $dir = Join-Path $RunDir $Name
    New-Item -ItemType Directory -Force $dir | Out-Null
    Invoke-VrMod xr dump --out $dir | Out-Null
    return $dir
}

function Pad { Invoke-VrMod pad @args | Out-Null }
function Head([string]$Pos, [string]$Extra = '') { if ($Extra) { Invoke-VrMod xr head $Pos $Extra.Split(' ') | Out-Null } else { Invoke-VrMod xr head $Pos | Out-Null } }

# Mean absolute difference (0-255) between two images, and stats of one image.
function Compare-Img([string]$A, [string]$B) {
    python -c "import sys;from PIL import Image;import numpy as np;s=(320,180);a=np.asarray(Image.open(sys.argv[1]).convert('RGB').resize(s),dtype=np.int16);b=np.asarray(Image.open(sys.argv[2]).convert('RGB').resize(s),dtype=np.int16);print(round(float(abs(a-b).mean()),2))" $A $B
}
function Img-Stats([string]$A) {
    python -c "import sys;from PIL import Image;import numpy as np;a=np.asarray(Image.open(sys.argv[1]).convert('L'),dtype=np.float32);print(round(float(a.mean()),1), round(float(a.std()),1))" $A
}

# Launch under xrsim and drive the pad: title -> Hot Lap -> race camera. Never finishes a lap (Hot Lap
# times go to Steam leaderboards). -OnLoading runs at the first wait for a button on the loading screen.
function Enter-HotLap([scriptblock]$OnLoading) {
    Start-GameXrsim
    Wait-State { param($s) $s.xr -and $s.headValid } 90 'OpenXR' | Out-Null
    Send-Cmd 'test'   # the mod blocks leaderboard uploads for the rest of a test session
    Start-Sleep 8
    Invoke-VrMod game focus | Out-Null
    # Title -> main menu -> Hot Lap (third entry) -> team -> event -> confirm.
    Pad tap A; Start-Sleep 3
    Pad tap DOWN --times 2 --gap 400; Start-Sleep 1
    Pad tap A; Start-Sleep 4
    Pad tap A; Start-Sleep 4
    Pad tap A; Start-Sleep 3
    Pad tap A
    # The loading screen waits for a button once the track is loaded, then the intro asks for A.
    $deadline = (Get-Date).AddSeconds(240)
    $first = $true
    while ((Get-Date) -lt $deadline) {
        Start-Sleep 5
        $st = Get-State
        if ($first -and $OnLoading) { & $OnLoading; $first = $false }
        if ($st.cameraState -eq 'Intro') { Start-Sleep 2; Shot 'intro' | Out-Null; Pad tap A; break }
        if ($st.mode -eq 'Race') { break }
        Pad tap A
    }
}

$script:Failures = 0
function Check([bool]$Ok, [string]$Msg) {
    if ($Ok) { Write-Host "PASS $Msg" -ForegroundColor Green } else { Write-Host "FAIL $Msg" -ForegroundColor Red; $script:Failures++ }
}
function Finish { Write-Host "artifacts: $RunDir"; if ($script:Failures) { Write-Host "$script:Failures check(s) failed"; exit 1 } else { Write-Host 'all checks passed'; exit 0 } }
