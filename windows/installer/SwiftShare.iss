#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #error "SourceDir must point to the self-contained Windows publish directory."
#endif
#ifndef OutputDir
  #error "OutputDir must point to the installer output directory."
#endif
#ifndef IconFile
  #error "IconFile must point to the generated Windows application icon."
#endif

[Setup]
AppId={{7D80DB35-0ECA-4BD3-87DF-4F3B86AD6A10}
AppName=Swift Share
AppVersion={#AppVersion}
AppPublisher=Mobin
DefaultDirName={localappdata}\Programs\Swift Share
DefaultGroupName=Swift Share
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
Uninstallable=yes
UninstallDisplayName=Swift Share
UninstallDisplayIcon={app}\SwiftShare.exe
SetupIconFile=..\Assets\SwiftShare.ico
OutputDir={#OutputDir}
OutputBaseFilename=Swift-Share-v{#AppVersion}-win-x64-Setup
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
SetupLogging=yes
VersionInfoVersion={#AppVersion}.0
VersionInfoProductName=Swift Share
VersionInfoCompany=Mobin

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Swift Share"; Filename: "{app}\SwiftShare.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\Swift Share"; Filename: "{app}\SwiftShare.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\SwiftShare.exe"; Description: "Launch Swift Share"; Flags: postinstall nowait skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\.swiftshare-installed"

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    SaveStringToFile(ExpandConstant('{app}\.swiftshare-installed'), 'Swift Share installer-managed installation', False);
end;
