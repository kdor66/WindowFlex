; WindowFlex setup. Built by build.ps1:
;   ISCC /DAppVersion=1.2.0 /DSourceDir=<publish dir> /DOutputDir=<dist> installer\WindowFlex.iss
; Code signing: pass /DSignCommand="signtool sign /sha1 <thumbprint> /fd sha256 /tr <timestamp url> /td sha256 $f"
; to ISCC. Unsigned builds stay unsigned and SmartScreen may warn; see README.

#ifndef AppVersion
  #define AppVersion "1.2.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\publish\setup"
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif

[Setup]
AppId={{7E1B3F52-8C4A-4D6E-9A21-5F0C7D2E1A34}
AppName=WindowFlex
AppVersion={#AppVersion}
AppVerName=WindowFlex {#AppVersion}
AppPublisher=WindowFlex
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\WindowFlex
DefaultGroupName=WindowFlex
DisableProgramGroupPage=yes
DisableDirPage=no
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.14393
OutputDir={#OutputDir}
OutputBaseFilename=WindowFlex_Setup_{#AppVersion}_x64
SetupIconFile=..\src\WindowFlex.UI\Assets\WindowFlex.ico
UninstallDisplayIcon={app}\WindowFlex.exe
UninstallDisplayName=WindowFlex
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
AppMutex=Local\WindowFlex.SingleInstance
CloseApplications=yes
RestartApplications=no
UsedUserAreasWarning=no
#ifdef SignCommand
SignTool=wfsign
SignedUninstaller=yes
#endif

#ifdef SignCommand
[SignTools]
Name: "wfsign"; Command: "{#SignCommand}"
#endif

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[CustomMessages]
english.AutoStartTask=Start WindowFlex when I sign in to Windows
turkish.AutoStartTask=Windows'ta oturum açtığımda WindowFlex'i başlat
english.LaunchApp=Start WindowFlex
turkish.LaunchApp=WindowFlex'i başlat

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "autostart"; Description: "{cm:AutoStartTask}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\WindowFlex"; Filename: "{app}\WindowFlex.exe"
Name: "{group}\{cm:UninstallProgram,WindowFlex}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\WindowFlex"; Filename: "{app}\WindowFlex.exe"; Tasks: desktopicon

[Registry]
; Same HKCU value AutoStartService manages, so the in-app toggle reflects the setup choice.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "WindowFlex"; ValueData: """{app}\WindowFlex.exe"" --tray"; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\WindowFlex.exe"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent

[Code]
// Settings live in %APPDATA%\WindowFlex and are deliberately left alone on upgrade and uninstall.

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'WindowFlex');
end;
