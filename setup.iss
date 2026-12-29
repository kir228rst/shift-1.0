[Setup]
AppId={{8B18843A-5074-4AB8-98A9-94D07854F686}
AppName=SHIFT
AppVersion=1.0
AppVerName=SHIFT 1.0
AppPublisher=SHIFT
AppPublisherURL=https://github.com/kir228rst/shift-1.0
AppSupportURL=https://github.com/kir228rst/shift-1.0/issues
DefaultDirName={localappdata}\Programs\SHIFT
DefaultGroupName=SHIFT
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=bin
OutputBaseFilename=SHIFT-1.0-Setup-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=assets\shift.ico
UninstallDisplayIcon={app}\Shift.exe
VersionInfoVersion=1.0.0.0
VersionInfoProductName=SHIFT
VersionInfoDescription=SHIFT 1.0 Setup
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "bin\Shift.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "assets\notices.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\SHIFT"; Filename: "{app}\Shift.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\SHIFT"; Filename: "{app}\Shift.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\Shift.exe"; Description: "{cm:LaunchProgram,SHIFT}"; Flags: nowait postinstall skipifsilent

[Code]
function InitializeSetup(): Boolean;
var
  ReleaseValue: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', ReleaseValue)
    and (ReleaseValue >= 528040);
  if not Result then
  begin
    if ActiveLanguage = 'ru' then
      MsgBox('Для SHIFT требуется .NET Framework 4.8 или новее.', mbError, MB_OK)
    else
      MsgBox('SHIFT requires .NET Framework 4.8 or later.', mbError, MB_OK);
  end;
end;
