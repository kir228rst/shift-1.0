#define AppBuild GetFileVersion("bin\Shift.exe")
#define ShortVersion Copy(AppBuild,1,Len(AppBuild)-2)
#if Copy(ShortVersion,Len(ShortVersion)-1,2)==".0"
  #define public DisplayVersion Copy(ShortVersion,1,Len(ShortVersion)-2)
#else
  #define public DisplayVersion ShortVersion
#endif
[Setup]
AppId={{8B18843A-5074-4AB8-98A9-94D07854F686}
AppName=SHIFT
AppVersion={#DisplayVersion}
AppVerName=SHIFT {#DisplayVersion}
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
OutputBaseFilename=SHIFT-{#DisplayVersion}-Setup-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=assets\shift.ico
UninstallDisplayIcon={app}\Shift.exe
VersionInfoVersion={#AppBuild}
VersionInfoProductName=SHIFT
VersionInfoDescription=SHIFT {#DisplayVersion} Setup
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
