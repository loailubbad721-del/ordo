[Setup]
AppId={{6B1F0C0E-6C0B-4A55-9E1B-0A7D0E7F0D0A}
AppName=ORDO
AppVersion=1.0.0
AppPublisher=ORDO
DefaultDirName={localappdata}\Programs\ORDO
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
DisableDirPage=yes
OutputDir=..\out
OutputBaseFilename=ORDO-Setup
SetupIconFile=..\App\ordo.ico
UninstallDisplayIcon={app}\ORDO.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ar"; MessagesFile: "compiler:Languages\Arabic.isl"

[Tasks]
Name: "desktop"; Description: "{cm:CreateDesktopIcon}"

[InstallDelete]
Type: filesandordirs; Name: "{app}\models"

[Files]
Source: "..\out\app\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\ORDO"; Filename: "{app}\ORDO.exe"
Name: "{autodesktop}\ORDO"; Filename: "{app}\ORDO.exe"; Tasks: desktop

[Run]
Filename: "{app}\ORDO.exe"; Description: "{cm:LaunchProgram,ORDO}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\ORDO.exe"; Parameters: "--quit"; RunOnceId: "quit"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM ORDO.exe"; Flags: runhidden; RunOnceId: "kill"

[UninstallDelete]
Type: filesandordirs; Name: "{userappdata}\ORDO"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "ORDO"; ValueType: none; Flags: uninsdeletevalue dontcreatekey

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code: Integer;
begin
  if FileExists(ExpandConstant('{app}\ORDO.exe')) then begin
    Exec(ExpandConstant('{app}\ORDO.exe'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Sleep(1500);
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM ORDO.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Sleep(300);
  end;
  Result := '';
end;
