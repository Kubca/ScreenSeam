#ifndef Version
  #define Version "1.1.0"
#endif

[Setup]
AppId={{7D1B8B0E-5C0B-4C55-9C59-3E0B5E0F2A61}
AppName=ScreenSeam
AppVersion={#Version}
AppPublisher=ScreenSeam
DefaultDirName={autopf}\ScreenSeam
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
CloseApplications=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\..\artifacts
OutputBaseFilename=ScreenSeam-setup
SetupIconFile=..\..\assets\icon\screenseam.ico
UninstallDisplayIcon={app}\ScreenSeam.exe
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "cs"; MessagesFile: "compiler:Languages\Czech.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"

[Files]
Source: "..\..\artifacts\ScreenSeam\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\ScreenSeam"; Filename: "{app}\ScreenSeam.exe"

[Run]
Filename: "{app}\ScreenSeam.exe"; Description: "{cm:LaunchProgram,ScreenSeam}"; Flags: nowait postinstall skipifsilent

[Code]
procedure Quit;
var
  Code: Integer;
begin
  if FileExists(ExpandConstant('{app}\seam.exe')) then
  begin
    Exec(ExpandConstant('{app}\seam.exe'), 'quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM ScreenSeamWindow.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Sleep(1500);
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM ScreenSeamWindow.exe /IM ScreenSeamSound.exe /IM ScreenSeamLock.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Quit;
  Result := '';
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Code: Integer;
begin
  if Step = usUninstall then
  begin
    Quit;
    Exec(ExpandConstant('{app}\ScreenSeam.exe'), '--grant remove-all', '', SW_HIDE, ewWaitUntilTerminated, Code);
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'ScreenSeam');
  end;
end;
