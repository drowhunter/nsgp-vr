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
# The mouse cursor is drawn on the virtual screen (Windows draws it outside the copied frame).
Add-Type -Namespace W -Name U -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern bool GetWindowRect(System.IntPtr h, out RECT r);
public struct RECT { public int Left, Top, Right, Bottom; }
'@
Invoke-VrMod game focus | Out-Null
$h = (Get-Process NSGP).MainWindowHandle
$wr = New-Object W.U+RECT; [W.U]::GetWindowRect($h, [ref]$wr) | Out-Null
foreach ($i in 0..8) { [W.U]::SetCursorPos([int](($wr.Left + $wr.Right) / 2 + $i * 6), [int](($wr.Top + $wr.Bottom) / 2)) | Out-Null; Start-Sleep -Milliseconds 60 }
$deadline = (Get-Date).AddSeconds(4); do { Start-Sleep -Milliseconds 250; $c = (Get-State).cursor } until ($c -or (Get-Date) -gt $deadline)
Check $c "mouse cursor shows on the virtual screen ($((Get-State).cursorWhy))"
$cdir = Dump-Eyes 'smoke-cursor'
$diff = Compare-Img $left (Join-Path $cdir xrsim_left.bmp)
Write-Host "eye with cursor vs without: $diff"
$desk = Shot 'smoke-desktop'
Write-Host "eye vs desktop difference: $(Compare-Img $left $desk) (screen panel is smaller than the eye, so not ~0)"
# B on the title screen is the game's Quit to desktop: one press must only warn, a second one quits.
Invoke-VrMod game focus | Out-Null
Pad tap B
$deadline = (Get-Date).AddSeconds(3); do { Start-Sleep -Milliseconds 200; $st = Get-State } until ($st.quitArmed -or (Get-Date) -gt $deadline)
Check ($st.quitArmed -and $st.toast -and (Get-Process NSGP -ErrorAction SilentlyContinue)) 'one B on the title screen warns and keeps the game running'
Dump-Eyes 'quit-warning' | Out-Null
Pad tap B
$deadline = (Get-Date).AddSeconds(10); do { Start-Sleep -Milliseconds 300 } until (-not (Get-Process NSGP -ErrorAction SilentlyContinue) -or (Get-Date) -gt $deadline)
Check (-not (Get-Process NSGP -ErrorAction SilentlyContinue)) 'a second B quits to desktop'
Stop-Process -Name NSGP -Force -ErrorAction SilentlyContinue
Finish
