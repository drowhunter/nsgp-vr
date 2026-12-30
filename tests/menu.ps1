# The virtual screen on a headset whose eyes are smaller than the window, and moving around the settings
# menu with only Tab, the arrow keys or the D-pad. Stays on the title screen.
param([string]$Eye = '1200x1800')
. (Join-Path $PSScriptRoot 'common.ps1')
function Until([scriptblock]$Cond, [int]$Seconds = 5) {
    $end = (Get-Date).AddSeconds($Seconds)
    do { $s = Get-State; if ($s -and (& $Cond $s)) { return $true }; Start-Sleep -Milliseconds 200 } while ((Get-Date) -lt $end)
    return $false
}
$env:XRSIM_EYE = $Eye
try { Start-GameXrsim } finally { $env:XRSIM_EYE = $null }
try {
    Wait-State { param($s) $s.xr -and $s.headValid } 60 'OpenXR' | Out-Null
    Send-Cmd 'test'
    Start-Sleep 6
    # The picture used to stop at the eye texture's width or height. Its last strips are the game's, not blank.
    $shot = Shot 'title'
    $edges = python -c "import sys;from PIL import Image;import numpy as np;a=np.asarray(Image.open(sys.argv[1]).convert('RGB'),dtype=np.float32);h,w=a.shape[:2];print(round(float(a[:,int(w*.9):].std((0,1)).max()),1),round(float(a[int(h*.9):].std((0,1)).max()),1),round(float(a[:int(h*.1)].std((0,1)).max()),1),w,h)" $shot
    $e = $edges.Split(' ')
    Check (([double]$e[0] -gt 5) -and ([double]$e[1] -gt 5) -and ([double]$e[2] -gt 5)) "eyes ${Eye}: the whole window is on the screen (right, bottom, top spread and size: $edges)"
    Dump-Eyes 'title-eye' | Out-Null

    Invoke-VrMod game focus | Out-Null
    Add-Type -Namespace W -Name K -MemberDefinition '[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, System.UIntPtr extra);'
    function Key([byte]$Vk, [uint32]$Ext = 0) { [W.K]::keybd_event($Vk, 0, $Ext, [UIntPtr]::Zero); Start-Sleep -Milliseconds 80; [W.K]::keybd_event($Vk, 0, 2 -bor $Ext, [UIntPtr]::Zero); Start-Sleep -Milliseconds 150 }
    Send-Cmd 'menu open'; Send-Cmd 'menu tab Mirrors'
    Check (Until { param($s) $s.settingsOpen -and $s.settingsItem -eq 'Side mirrors' }) 'menu opens on the first setting'
    Key 0x09
    Check (Until { param($s) $s.settingsTab -eq 'Rear view' }) 'the Tab key moves to the next tab'
    Key 0x26 1   # Up
    Check (Until { param($s) $s.settingsItem -eq 'tabs' }) 'Up from the first setting selects the tab row'
    Dump-Eyes 'menu-tabs' | Out-Null
    Key 0x27 1   # Right
    Check (Until { param($s) $s.settingsTab -eq 'HUD' -and $s.settingsItem -eq 'tabs' }) 'Right on the tab row moves to the next tab'
    Pad tap LEFT
    Check (Until { param($s) $s.settingsTab -eq 'Rear view' }) 'D-pad Left on the tab row moves back'
    Pad tap A
    Check (Until { param($s) $s.settingsItem -eq 'Rear-view mirror' }) 'A on the tab row enters the tab'
    Key 0xDD   # ]
    Check (Until { param($s) $s.settingsTab -eq 'HUD' }) '] moves to the next tab'
    Key 0xDB   # [
    Check (Until { param($s) $s.settingsTab -eq 'Rear view' }) '[ moves back'
    # A button bound to a tab step: binding it doesn't move, pressing it does. Cleared again below.
    Send-Cmd 'menu tab Menu'; Send-Cmd 'menu select Button: next tab'; Send-Cmd 'menu activate'
    Check (Until { param($s) $s.binding }) 'the next-tab binding waits for a button'
    Pad tap Y
    Check (Until { param($s) -not $s.binding }) 'Y is bound to it'
    Start-Sleep 1
    Check ((Get-State).settingsTab -eq 'Menu') 'the press that binds it does not switch tabs'
    Pad tap Y
    Check (Until { param($s) $s.settingsTab -eq 'Mirrors' }) 'the bound button moves to the next tab'
    Send-Cmd 'menu tab Menu'; Send-Cmd 'menu select Button: next tab'; Send-Cmd 'menu reset'; Start-Sleep 1
    Dump-Eyes 'menu-menutab' | Out-Null
    Pad tap B
    Check (Until { param($s) -not $s.settingsOpen }) 'B closes the menu'
    Start-Sleep 1
    Check (-not (Get-State).quitArmed) 'and that B is not a Back in the game'
} finally { Stop-Process -Name NSGP -Force -ErrorAction SilentlyContinue }
Finish
