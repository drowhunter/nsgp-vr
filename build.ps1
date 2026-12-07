param(
    [string]$Game = (Join-Path $PSScriptRoot '..\New Star GP\release'),
    [string]$Loader = 'D:\Modding\Tools\BepinEx\5\BepInEx_win_x64_5.4.23.2.zip',
    [string]$Uuvr = 'D:\Modding\uuvr',
    [switch]$Deploy
)
# Builds NSGPVR into build\package (a tree laid out like the game folder) and, with -Deploy,
# copies it into the game. The OpenXR plugin is Unity's, recompiled by uuvr (GPL-3).
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $Game = (Resolve-Path $Game).Path
    $managed = Join-Path $Game 'NSGP_Data\Managed'
    $out = Join-Path $PSScriptRoot 'build\package'
    $plugin = Join-Path $out 'BepInEx\plugins\NSGPVR'
    if (Test-Path $out) { Remove-Item $out -Recurse -Force }
    New-Item -ItemType Directory -Force $plugin | Out-Null
    Expand-Archive -LiteralPath $Loader -DestinationPath $out -Force
    $core = Join-Path $out 'BepInEx\core'

    # Unity XR Management + OpenXR managed assemblies (built from uuvr for Unity 2020+ Mono).
    $xrLib = Join-Path $PSScriptRoot 'lib\xr'
    if (!(Test-Path "$xrLib\Uuvr.XR.OpenXR.dll")) {
        dotnet build "$Uuvr\Uuvr.XR.OpenXR\Uuvr.XR.OpenXR.csproj" -c modern-mono "-p:OutputPath=$xrLib\" -nologo -v:q
        if ($LASTEXITCODE) { throw 'uuvr XR build failed' }
    }
    Copy-Item "$xrLib\Uuvr.XR.Management.dll","$xrLib\Uuvr.XR.OpenXR.dll" $plugin

    # Native OpenXR plugin + loader, and the subsystem manifest Unity scans at startup.
    $natives = Join-Path $out 'NSGP_Data\Plugins\x86_64'
    New-Item -ItemType Directory -Force $natives | Out-Null
    Copy-Item "$Uuvr\Uuvr.Patcher\CopyToGame\Plugins\x64\UnityOpenXR.dll","$Uuvr\Uuvr.Patcher\CopyToGame\Plugins\x64\openxr_loader.dll" $natives
    $subsys = Join-Path $out 'NSGP_Data\UnitySubsystems\UnityOpenXR'
    New-Item -ItemType Directory -Force $subsys | Out-Null
    Copy-Item "$Uuvr\Uuvr.Patcher\CopyToGame\Data\UnitySubsystems\UnityOpenXR\UnitySubsystemsManifest.json" $subsys

    $sdk = (dotnet --list-sdks | Select-Object -Last 1)
    if ($sdk -notmatch '^(\S+) \[(.+)\]') { throw 'Install the .NET SDK' }
    $csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
    $refs = @('mscorlib','System','System.Core','netstandard','Assembly-CSharp','Rewired_Core','Unity.TextMeshPro',
        'UnityEngine','UnityEngine.CoreModule','UnityEngine.IMGUIModule','UnityEngine.InputLegacyModule',
        'UnityEngine.UIModule','UnityEngine.UI','UnityEngine.XRModule','UnityEngine.VRModule','UnityEngine.SubsystemsModule',
        'UnityEngine.ScreenCaptureModule','UnityEngine.JSONSerializeModule','UnityEngine.ImageConversionModule','UnityEngine.AnimationModule','UnityEngine.PhysicsModule','UnityEngine.TextRenderingModule') |
        Where-Object { Test-Path "$managed\$_.dll" } | ForEach-Object { "/reference:$managed\$_.dll" }
    dotnet $csc /nologo /deterministic+ /target:library /nostdlib+ /optimize+ /langversion:latest /nowarn:CS0436 `
        "/out:$plugin\NSGPVR.dll" "/reference:$core\BepInEx.dll" "/reference:$core\0Harmony.dll" `
        "/reference:$xrLib\Uuvr.XR.Management.dll" "/reference:$xrLib\Uuvr.XR.OpenXR.dll" `
        @refs @(Get-ChildItem src/*.cs | ForEach-Object FullName) | Tee-Object -Variable cscOut | Out-Null
    if ($LASTEXITCODE) { $cscOut | Where-Object { $_ -match 'error' } | Write-Host; throw 'Plugin compilation failed' }
    Copy-Item README.md $plugin -ErrorAction SilentlyContinue
    # Licenses of the Unity XR, uuvr and OpenXR loader files shipped above.
    Copy-Item licenses (Join-Path $plugin 'licenses') -Recurse

    if ($Deploy) {
        if (Get-Process NSGP -ErrorAction SilentlyContinue | Where-Object { !$_.Path -or $_.Path -eq (Join-Path $Game 'NSGP.exe') }) { throw 'Exit the target NSGP copy before deploying' }
        # Only add or refresh our files; never overwrite a loader file that differs (another mod's BepInEx).
        foreach ($file in Get-ChildItem $out -Recurse -File) {
            $rel = $file.FullName.Substring($out.Length + 1)
            $target = Join-Path $Game $rel
            $ours = $rel -like 'BepInEx\plugins\NSGPVR\*' -or $rel -like 'NSGP_Data\*'
            if ((Test-Path -LiteralPath $target) -and !$ours) {
                if ((Get-FileHash $target).Hash -ne (Get-FileHash $file.FullName).Hash) { Write-Host "keeping existing $rel"; continue }
            }
            New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
            Copy-Item -LiteralPath $file.FullName -Destination $target -Force
        }
        Write-Host "Deployed to $Game"
    }
} finally { Pop-Location }
