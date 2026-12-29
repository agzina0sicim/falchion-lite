#ifndef MyAppName
  #define MyAppName "Falchion Lite"
#endif
#ifndef MyAppExeName
  #define MyAppExeName "Falchion.App.exe"
#endif
#ifndef MyAutostartValueName
  #define MyAutostartValueName "Falchion-Lite"
#endif
#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif
#ifndef MyAppPublisher
  #define MyAppPublisher "falchion-lite"
#endif
#ifndef MyAppURL
  #define MyAppURL "https://github.com/agzina0sicim/falchion-lite"
#endif
#ifndef PublishDir
  #define PublishDir "..\artifacts\Falchion.App-win-x64"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts\installer"
#endif

#define RunKeyPath "Software\Microsoft\Windows\CurrentVersion\Run"
#define StartupApprovedRunKeyPath "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"

[Setup]
; Fixed AppId for clean in-place upgrades (never change!)
AppId={{8F3B4A7E-5D2C-4E91-B6A0-3C7D9E1F2A84}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
LicenseFile=..\LICENSE

; Strict per-user installation without admin privileges
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\{#MyAppName}
UsePreviousAppDir=yes
UsePreviousTasks=yes
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

; Icons, "Apps & Features" metadata, and output file
SetupIconFile=..\Falchion.App\Assets\falchion.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
OutputDir={#OutputDir}
OutputBaseFilename=FalchionLite-Setup-{#MyAppVersion}-win-x64
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

; Gracefully detect and close a running instance before update/uninstall
AppMutex=Local\Falchion-Lite.SingleInstance
CloseApplications=yes
CloseApplicationsFilter={#MyAppExeName}
RestartApplications=no

; Do not touch personal user data in %APPDATA%\Falchion-Lite\

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
english.AutostartGroup=Startup:
english.AutostartTask=Start with Windows (minimized in system tray)
english.DesktopIconTask=Create a desktop shortcut
english.LaunchAfterInstall=Launch Falchion Lite now

[Tasks]
Name: "autostart"; Description: "{cm:AutostartTask}"; GroupDescription: "{cm:AutostartGroup}"; Flags: unchecked
Name: "desktopicon"; Description: "{cm:DesktopIconTask}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD_PARTY_NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
; Shared source of truth for the installer, in-app toggle, and Windows Task Manager
Root: HKCU; Subkey: "{#RunKeyPath}"; ValueType: string; ValueName: "{#MyAutostartValueName}"; ValueData: """{app}\{#MyAppExeName}"" --tray"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchAfterInstall}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\{#MyAppExeName}"; Flags: nowait skipifnotsilent; Check: ShouldRelaunchAfterSilent

[Code]
const
  EVENT_MODIFY_STATE = $0002;
  SYNCHRONIZE = $00100000;
  RunKeyPath = '{#RunKeyPath}';
  StartupApprovedRunKeyPath = '{#StartupApprovedRunKeyPath}';
  AutostartValueName = '{#MyAutostartValueName}';
  ShutdownEventName = 'Local\Falchion-Lite.Shutdown';
  SingleInstanceMutexName = 'Local\Falchion-Lite.SingleInstance';

var
  HadAutostartAtStart: Boolean;
  AutostartTaskSynced: Boolean;

function OpenEventW(dwDesiredAccess: DWORD; bInheritHandle: BOOL; lpName: string): THandle;
  external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(hEvent: THandle): BOOL;
  external 'SetEvent@kernel32.dll stdcall';
function OpenMutexW(dwDesiredAccess: DWORD; bInheritHandle: BOOL; lpName: string): THandle;
  external 'OpenMutexW@kernel32.dll stdcall';
function CloseHandle(hObject: THandle): BOOL;
  external 'CloseHandle@kernel32.dll stdcall';

function IsAppMutexActive(): Boolean;
var
  MutexHandle: THandle;
begin
  MutexHandle := OpenMutexW(SYNCHRONIZE, False, SingleInstanceMutexName);
  if MutexHandle <> 0 then
  begin
    CloseHandle(MutexHandle);
    Result := True;
  end
  else
  begin
    Result := False;
  end;
end;

procedure RequestGracefulAppShutdown();
var
  EventHandle: THandle;
  WaitedMs: Integer;
begin
  if not IsAppMutexActive() then
    Exit;

  EventHandle := OpenEventW(EVENT_MODIFY_STATE, False, ShutdownEventName);
  if EventHandle <> 0 then
  begin
    SetEvent(EventHandle);
    CloseHandle(EventHandle);
  end;

  WaitedMs := 0;
  while IsAppMutexActive() and (WaitedMs < 3000) do
  begin
    Sleep(100);
    WaitedMs := WaitedMs + 100;
  end;
end;

function ShouldRelaunchAfterSilent(): Boolean;
begin
  Result := WizardSilent and (CompareText(ExpandConstant('{param:relaunch|0}'), '1') = 0);
end;

procedure DeleteAutostartValue();
begin
  RegDeleteValue(HKCU, RunKeyPath, AutostartValueName);
  RegDeleteValue(HKCU, StartupApprovedRunKeyPath, AutostartValueName);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  RequestGracefulAppShutdown();
  Result := '';
end;

function InitializeUninstall(): Boolean;
begin
  RequestGracefulAppShutdown();
  Result := True;
end;

function InitializeSetup(): Boolean;
begin
  HadAutostartAtStart := RegValueExists(HKCU, RunKeyPath, AutostartValueName);
  AutostartTaskSynced := False;
  Result := True;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  { Reflect the actual registry state on updates (even if changed inside the app) }
  if (CurPageID = wpSelectTasks) and (not AutostartTaskSynced) then
  begin
    if HadAutostartAtStart then
      WizardSelectTasks('autostart')
    else
      WizardSelectTasks('!autostart');
    AutostartTaskSynced := True;
  end;
end;

function HasExplicitTasksParameter(): Boolean;
var
  I: Integer;
  Param: string;
begin
  Result := False;
  for I := 1 to ParamCount do
  begin
    Param := Uppercase(ParamStr(I));
    if (Pos('/TASKS=', Param) = 1) or (Pos('/MERGETASKS=', Param) = 1) then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  CommandLine: string;
begin
  if CurStep = ssPostInstall then
  begin
    CommandLine := '"' + ExpandConstant('{app}\{#MyAppExeName}') + '" --tray';

    if WizardSilent then
    begin
      if not HasExplicitTasksParameter() then
      begin
        if HadAutostartAtStart then
          RegWriteStringValue(HKCU, RunKeyPath, AutostartValueName, CommandLine)
        else
          DeleteAutostartValue();
      end;
    end
    else if AutostartTaskSynced and HadAutostartAtStart and (not WizardIsTaskSelected('autostart')) then
    begin
      { User explicitly unchecked autostart in the update wizard }
      DeleteAutostartValue();
    end;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  { Reliably remove the autostart entry even if it was enabled later inside the app.
    Personal data in %APPDATA%\Falchion-Lite\ is intentionally left untouched. }
  if CurUninstallStep = usUninstall then
  begin
    DeleteAutostartValue();
  end;
end;
