param(
    [string]$Game = (Join-Path $PSScriptRoot '..\New Star GP\release'),
    [string]$Loader = 'D:\Modding\Tools\BepinEx\5\BepInEx_win_x64_5.4.23.2.zip',
    [string]$Uuvr = 'D:\Modding\uuvr',
    [switch]$NoSetup
)
# Builds the three New Star GP plugins and bundles them with BepInEx:
#   NSGPVR                 (this repository)
#   NsgpWheel              (external/nsgp-ffb)
#   NewStarGPTelemetryMod  (external/NewStarGP-TelemetryMod, with external/SharedLib and external/telemetry-lib)
# Writes build\NSGPVR_Bundle_<version>.zip (extract into the game folder; installs all three) and, unless
# -NoSetup, build\NSGPVR_Bundle_<version>_Setup.exe (Inno Setup 6; the player picks the plugins).
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $Game = (Resolve-Path $Game).Path
    $Loader = (Resolve-Path -LiteralPath $Loader).Path
    if ((Get-FileHash -LiteralPath $Loader).Hash -ne '0FFCFABEEACE36CD03FD56E6BAB7FEE4FBB9D27B52C95993920C38F7ABD602D1') {
        throw 'The bundle requires the pinned BepInEx 5.4.23.2 Windows x64 ZIP.'
    }
    $compiler = $null
    if (!$NoSetup) { $compiler = (Get-Command ISCC.exe -ErrorAction Stop).Source }

    $ext = Join-Path $PSScriptRoot 'external'
    foreach ($m in 'nsgp-ffb\build.ps1','NewStarGP-TelemetryMod\NewStarGPTelemetryMod.csproj','SharedLib\SharedLib.projitems','telemetry-lib\TelemetryLib.csproj') {
        if (!(Test-Path (Join-Path $ext $m))) {
            git submodule update --init --recursive
            if ($LASTEXITCODE) { throw 'git submodule update failed' }
            break
        }
    }

    # 1. NSGPVR: build\package is a game-folder tree with BepInEx, the plugin and the OpenXR natives.
    & "$PSScriptRoot\build.ps1" -Game $Game -Loader $Loader -Uuvr $Uuvr
    $vrPackage = Join-Path $PSScriptRoot 'build\package'
    $vrVersion = [regex]::Match((Get-Content -Raw src\Plugin.cs), 'Version\s*=\s*"([^"]+)"').Groups[1].Value
    if (!$vrVersion) { throw 'NSGPVR version not found in src\Plugin.cs' }

    # 2. NsgpWheel: its own build (CMake for the native DirectInput bridge, then the plugin).
    & "$ext\nsgp-ffb\build.ps1" -Game $Game -Loader $Loader
    $wheelDir = Join-Path $ext 'nsgp-ffb\build\package\BepInEx\plugins\NsgpWheel'

    # 3. Telemetry mod: an SDK project that compiles against the game's Assembly-CSharp (publicized at build).
    $teleSrc = Join-Path $ext 'NewStarGP-TelemetryMod'
    Copy-Item "$Game\NSGP_Data\Managed\Assembly-CSharp.dll" "$teleSrc\libs\" -Force   # ignored by its .gitignore
    $teleOut = Join-Path $PSScriptRoot 'build\telemetry'
    if (Test-Path $teleOut) { Remove-Item $teleOut -Recurse -Force }
    # GameDir points its after-build copy at a folder that never exists, so it never copies into a game.
    dotnet build "$teleSrc\NewStarGPTelemetryMod.csproj" -c Release -nologo -v:q "-o:$teleOut" "-p:GameDir=$teleOut\none\"
    if ($LASTEXITCODE) { throw 'Telemetry mod build failed' }

    # Bundle tree: everything as it sits in the game folder.
    $bundle = Join-Path $PSScriptRoot 'build\bundle'
    if (Test-Path $bundle) { Remove-Item $bundle -Recurse -Force }
    Copy-Item $vrPackage $bundle -Recurse
    $plugins = Join-Path $bundle 'BepInEx\plugins'
    $wheel = New-Item -ItemType Directory -Force "$plugins\NsgpWheel"
    Copy-Item "$wheelDir\NsgpWheel.dll","$wheelDir\NsgpDirectInput.dll","$wheelDir\README.md" $wheel
    Copy-Item "$wheelDir\docs" $wheel -Recurse
    $tele = New-Item -ItemType Directory -Force "$plugins\NewStarGPTelemetryMod"
    Copy-Item "$teleOut\NewStarGPTelemetryMod.dll","$teleOut\TelemetryLib.dll","$teleSrc\README.md" $tele

    $versions = [ordered]@{
        NSGPVR = $vrVersion
        NsgpWheel = (Get-Item "$wheel\NsgpWheel.dll").VersionInfo.ProductVersion
        Telemetry = (Get-Item "$tele\NewStarGPTelemetryMod.dll").VersionInfo.ProductVersion -replace '\+.*$', ''
    }
    $versions.GetEnumerator() | ForEach-Object { Write-Host ("{0,-10} {1}" -f $_.Key, $_.Value) }

    $name = "NSGPVR_Bundle_$vrVersion"
    $zip = Join-Path $PSScriptRoot "build\$name.zip"
    if (Test-Path $zip) { Remove-Item $zip -Force }
    # Compress-Archive skips dot files (.doorstop_version), and ZipFile.CreateFromDirectory in Windows
    # PowerShell writes backslash entry names, so add each file with a forward-slash name.
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in Get-ChildItem $bundle -Recurse -File -Force) {
            $entry = $file.FullName.Substring($bundle.Length + 1).Replace('\', '/')
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entry, [IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $archive.Dispose() }
    Write-Host "Wrote $zip"

    if ($compiler) {
        & $compiler /Q "/DBundleVersion=$vrVersion" "/DVrVersion=$($versions.NSGPVR)" "/DWheelVersion=$($versions.NsgpWheel)" `
            "/DTelemetryVersion=$($versions.Telemetry)" "/DBundleDir=$bundle" "/DLicenseDir=$ext\nsgp-ffb\installer\licenses" `
            "/DOutputName=${name}_Setup" "$PSScriptRoot\installer\setup.iss"
        if ($LASTEXITCODE) { throw 'Installer compilation failed' }
        Write-Host "Wrote $(Join-Path $PSScriptRoot "build\${name}_Setup.exe")"
    }
} finally { Pop-Location }
