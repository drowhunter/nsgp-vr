; New Star GP mod bundle: NSGPVR, NsgpWheel and the telemetry mod, each optional (at least one).
; Built by build_installer.ps1, which passes BundleDir (the game-folder tree), LicenseDir, the versions
; and OutputName.

[Setup]
AppId=NsgpVrBundle
AppName=New Star GP VR, Wheel and Telemetry mods
AppVersion={#BundleVersion}
VersionInfoVersion={#BundleVersion}.0
VersionInfoProductTextVersion={#BundleVersion}
DefaultDirName={code:DetectGame}
DisableDirPage=no
AppendDefaultDirName=no
UsePreviousAppDir=no
DirExistsWarning=no
Uninstallable=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\build
OutputBaseFilename={#OutputName}
Compression=lzma2
WizardStyle=modern
CloseApplications=no

[Messages]
SelectDirDesc=Select the New Star GP game folder.
SelectDirLabel3=Setup looks for New Star GP in your Steam libraries. Browse to the folder containing NSGP.exe if needed.
SelectComponentsDesc=Which mods should be installed?
SelectComponentsLabel2=Untick any mod you don't want. At least one must stay selected. BepInEx 5 is installed with them if the game doesn't have it yet.

[Types]
Name: "custom"; Description: "Choose the mods"; Flags: iscustom

[Components]
Name: "vr"; Description: "New Star GP VR {#VrVersion}: play in an OpenXR headset"; Types: custom
Name: "wheel"; Description: "NsgpWheel {#WheelVersion}: steering wheels, pedals, shifters and force feedback"; Types: custom
Name: "telemetry"; Description: "Telemetry mod {#TelemetryVersion}: sends car telemetry over UDP for motion rigs"; Types: custom

[Files]
; BepInEx 5.4.23.2, only into a game without a loader.
Source: "{#BundleDir}\winhttp.dll"; DestDir: "{app}"; Flags: ignoreversion; Check: NeedsLoader
Source: "{#BundleDir}\doorstop_config.ini"; DestDir: "{app}"; Flags: ignoreversion; Check: NeedsLoader
Source: "{#BundleDir}\.doorstop_version"; DestDir: "{app}"; Flags: ignoreversion; Check: NeedsLoader
Source: "{#BundleDir}\BepInEx\core\*"; DestDir: "{app}\BepInEx\core"; Flags: ignoreversion; Check: NeedsLoader
Source: "{#LicenseDir}\*.txt"; DestDir: "{app}\BepInEx\licenses"; Check: NeedsLoader
Source: "{#LicenseDir}\UnityDoorstop-4.3.0-source.zip"; DestDir: "{app}\BepInEx\licenses"; Check: NeedsLoader

; NSGPVR: the plugin, Unity's OpenXR plugin and loader, and the subsystem manifest Unity scans at startup.
Source: "{#BundleDir}\BepInEx\plugins\NSGPVR\*"; DestDir: "{code:PluginsDir}\NSGPVR"; Flags: ignoreversion recursesubdirs; Components: vr
Source: "{#BundleDir}\NSGP_Data\*"; DestDir: "{app}\NSGP_Data"; Flags: ignoreversion recursesubdirs; Components: vr

; NsgpWheel: the plugin and its native DirectInput bridge.
Source: "{#BundleDir}\BepInEx\plugins\NsgpWheel\*"; DestDir: "{code:PluginsDir}\NsgpWheel"; Flags: ignoreversion recursesubdirs; Components: wheel

; Telemetry mod and its TelemetryLib.
Source: "{#BundleDir}\BepInEx\plugins\NewStarGPTelemetryMod\*"; DestDir: "{code:PluginsDir}\NewStarGPTelemetryMod"; Flags: ignoreversion recursesubdirs; Components: telemetry

[Code]
var
  InstallLoader: Boolean;
  Plugins: String;

function GameAt(Folder: String): String;
begin
  Result := '';
  if FileExists(AddBackslash(Folder) + 'NSGP.exe') then Result := Folder
  else if FileExists(AddBackslash(Folder) + 'release\NSGP.exe') then
    Result := AddBackslash(Folder) + 'release';
end;

function VdfValue(Line, Key: String): String;
var
  Prefix: String;
begin
  Result := '';
  Line := Trim(Line);
  Prefix := '"' + Key + '"';
  if Pos(Prefix, Line) <> 1 then Exit;
  Line := Trim(Copy(Line, Length(Prefix) + 1, Length(Line)));
  if (Length(Line) < 2) or (Line[1] <> '"') then Exit;
  Delete(Line, 1, 1);
  if Pos('"', Line) = 0 then Exit;
  Result := Copy(Line, 1, Pos('"', Line) - 1);
  StringChangeEx(Result, '\\', '\', True);
end;

function GameInLibrary(LibraryRoot: String): String;
var
  Apps, Name: String;
  Lines: TArrayOfString;
  I: Integer;
begin
  Apps := AddBackslash(LibraryRoot) + 'steamapps\';
  Result := '';
  if LoadStringsFromFile(Apps + 'appmanifest_2217580.acf', Lines) then
    for I := 0 to GetArrayLength(Lines) - 1 do begin
      Name := VdfValue(Lines[I], 'installdir');
      if Name <> '' then begin
        Result := GameAt(Apps + 'common\' + Name);
        if Result <> '' then Exit;
      end;
    end;
  Result := GameAt(Apps + 'common\New Star GP');
end;

function DetectGame(Param: String): String;
var
  Steam, LibraryRoot: String;
  Lines: TArrayOfString;
  I: Integer;
begin
  if not RegQueryStringValue(HKCU, 'Software\Valve\Steam', 'SteamPath', Steam) then
    if not RegQueryStringValue(HKLM32, 'Software\Valve\Steam', 'InstallPath', Steam) then
      Steam := ExpandConstant('{commonpf32}\Steam');
  Result := GameInLibrary(Steam);
  if Result <> '' then Exit;
  if LoadStringsFromFile(AddBackslash(Steam) + 'steamapps\libraryfolders.vdf', Lines) then
    for I := 0 to GetArrayLength(Lines) - 1 do begin
      LibraryRoot := VdfValue(Lines[I], 'path');
      if LibraryRoot <> '' then begin
        Result := GameInLibrary(LibraryRoot);
        if Result <> '' then Exit;
      end;
    end;
  Result := AddBackslash(Steam) + 'steamapps\common\New Star GP';
end;

function NeedsLoader: Boolean;
begin
  Result := InstallLoader;
end;

function PluginsDir(Param: String): String;
begin
  Result := Plugins;
end;

{ Checks the chosen folder and finds where plugins go: a new BepInEx in the game folder, or the
  plugins folder of the enabled BepInEx 5 that doorstop_config.ini points to. }
function CheckGame: String;
var
  Game, Config, Target, Core, Enabled: String;
  MS, LS: Cardinal;
begin
  Game := AddBackslash(WizardDirValue);
  Log('Checking game folder ' + Game);
  Config := Game + 'doorstop_config.ini';
  InstallLoader := not FileExists(Config);
  Result := 'Select the game folder containing NSGP.exe and NSGP_Data.';
  if not FileExists(Game + 'NSGP.exe') or not DirExists(Game + 'NSGP_Data') then Exit;
  if InstallLoader then begin
    Result := 'Found existing loader files without doorstop_config.ini. Repair or remove the existing loader before installing.';
    if DirExists(Game + 'BepInEx') or FileExists(Game + 'winhttp.dll') or
       FileExists(Game + '.doorstop_version') or FileExists(Game + 'version.dll') then Exit;
    Plugins := Game + 'BepInEx\plugins';
  end else begin
    Target := GetIniString('General', 'target_assembly', '', Config);
    Enabled := GetIniString('General', 'enabled', 'true', Config);
    if Target = '' then begin
      Target := GetIniString('UnityDoorstop', 'targetAssembly', '', Config);
      Enabled := GetIniString('UnityDoorstop', 'enabled', 'true', Config);
    end;
    Result := 'Doorstop is disabled. Enable your existing BepInEx installation before installing the mods.';
    if (CompareText(Trim(Enabled), 'true') <> 0) and (Trim(Enabled) <> '1') then Exit;
    Target := RemoveQuotes(Trim(Target));
    StringChangeEx(Target, '/', '\', True);
    if ExtractFileDrive(Target) = '' then Target := Game + Target;
    Target := ExpandFileName(Target);
    Core := ExtractFileDir(Target);
    Result := 'doorstop_config.ini must point to an installed BepInEx 5 preloader in its core folder. Check the configured path before installing.';
    if (CompareText(ExtractFileName(Target), 'BepInEx.Preloader.dll') <> 0) or
       (CompareText(ExtractFileName(Core), 'core') <> 0) or not FileExists(Target) then Exit;
    if not GetVersionNumbers(Core + '\BepInEx.dll', MS, LS) then Exit;
    if MS shr 16 <> 5 then Exit;
    Plugins := ExtractFileDir(Core) + '\plugins';
  end;
  Result := '';
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Problem: String;
begin
  Result := True;
  if CurPageID = wpSelectDir then begin
    Problem := CheckGame;
    Result := Problem = '';
    if not Result then SuppressibleMsgBox(Problem, mbError, MB_OK, IDOK);
  end else if CurPageID = wpSelectComponents then begin
    Result := WizardSelectedComponents(False) <> '';
    if not Result then SuppressibleMsgBox('Select at least one mod to install.', mbError, MB_OK, IDOK);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := CheckGame;
  if (Result = '') and (WizardSelectedComponents(False) = '') then
    Result := 'Select at least one mod to install.';
end;
