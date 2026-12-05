# In-race UI under xrsim: hints on the HUD panel, full-screen race menus on the virtual screen,
# the pit stop view (pit camera, minigame UI on the panel, helmet hidden from the VR eye).
# Quits before a lap can finish (Hot Lap times go to Steam leaderboards).
param([switch]$NoLaunch)
. (Join-Path $PSScriptRoot 'common.ps1')

function Left([string]$Dir) { Join-Path $Dir 'xrsim_left.bmp' }

if (!$NoLaunch) {
    Enter-HotLap -OnLoading {
        $s = Get-State
        Check ($s.mode -eq 'Screen') "loading screen is on the virtual screen ($($s.mode), $($s.reason))"
        Shot 'loading-window' | Out-Null
        Dump-Eyes 'loading' | Out-Null
    }
}
$s = Wait-State { param($s) $s.mode -eq 'Race' } 60 'Race view'
Check ($s.rig[1] -gt -30000) 'race view active'
Invoke-VrMod xr head reset | Out-Null
Send-Cmd 'followcfg 4'; Start-Sleep 1.5
$base = [int](Get-State).hudCanvases
$d0 = Dump-Eyes 'race'

# A RaceMenus hint (quick start) goes on the HUD panel.
Send-Cmd 'uiobj RaceMenus/QuickStartHint on'; Send-Cmd 'uiobj RaceMenus/QuickStartHint/Canvas on'; Start-Sleep 1.5
$s = Get-State
Check ($s.mode -eq 'Race' -and $s.hudCanvases -gt $base) "quick start hint redirected to the HUD panel ($base -> $($s.hudCanvases))"
$dh = Dump-Eyes 'race-hint'
Write-Host "eye difference with the hint: $(Compare-Img (Left $d0) (Left $dh))"
Send-Cmd 'uiobj RaceMenus/QuickStartHint off'; Start-Sleep 1

# A full-screen race menu switches to the virtual screen, and back when it closes.
Send-Cmd 'uiobj RaceMenus/Interstitial on'; Send-Cmd 'uiobj RaceMenus/Interstitial/Canvas on'
$s = Wait-State { param($s) $s.mode -eq 'Screen' } 10 'Screen for a race menu'
Check ($s.reason -eq 'menu Interstitial') "race menu shows on the virtual screen ($($s.reason))"
Check ($s.hudCanvases -eq 0) 'HUD canvases restored for the menu'
Shot 'menu-window' | Out-Null
Dump-Eyes 'race-menu' | Out-Null
Send-Cmd 'uiobj RaceMenus/Interstitial off'
Wait-State { param($s) $s.mode -eq 'Race' } 10 'Race after the menu' | Out-Null
Check $true 'race view back after the menu closes'

# Pit stop view: pit camera live, minigame UI on the panel, still the 6DOF race view.
$before = [int](Get-State).hudCanvases
Send-Cmd 'pitview on'; Start-Sleep 2
$s = Get-State
Check ($s.mode -eq 'Race' -and $s.pit) "pit view stays in the race view (pit=$($s.pit))"
Check ($s.hudCanvases -gt $before) "pit minigame UI redirected to the HUD panel ($before -> $($s.hudCanvases))"
Shot 'pit-window' | Out-Null
$dp = Dump-Eyes 'pit'
$m, $sd = (Img-Stats (Left $dp)).Split(' ')
Check ([double]$sd -gt 10) "pit view renders (std $sd)"

# Helmet: the game shows it in the pits; the onboard VR eye must not.
Send-Cmd 'helmet on'; Start-Sleep 1.5
$s = Get-State
Check ($s.helmetHidden -gt 0) "helmet hidden from the VR eye while the game shows it ($($s.helmetHidden) renderers)"
$dhm = Dump-Eyes 'pit-helmet-hidden'
Send-Cmd 'hidehelmet off'; Start-Sleep 1.5
$dhs = Dump-Eyes 'pit-helmet-shown'
Send-Cmd 'hidehelmet on'
Write-Host "eye difference helmet hidden vs shown: $(Compare-Img (Left $dhm) (Left $dhs))"
Send-Cmd 'helmet off'; Send-Cmd 'pitview off'; Start-Sleep 2
$s = Get-State
Check ($s.mode -eq 'Race' -and -not $s.pit) 'pit view closed'

# Leave without finishing a lap.
Stop-Process -Name NSGP -Force
Finish
