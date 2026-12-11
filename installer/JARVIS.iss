#ifndef AppVersion
  #define AppVersion "3.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish"
#endif

[Setup]
AppId={{B7C21A45-896B-4DD2-BDCE-82722E9F1123}
AppName=JARVIS V3
AppVersion={#AppVersion}
AppPublisher=JARVIS V3 Project
DefaultDirName={localappdata}\Programs\JARVIS V3
DefaultGroupName=JARVIS V3
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
OutputDir=Output
OutputBaseFilename=JARVIS_V3_Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\JARVIS.exe
SetupLogging=yes
CloseApplications=force
RestartApplications=no

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\JARVIS V3"; Filename: "{app}\JARVIS.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\JARVIS V3"; Filename: "{app}\JARVIS.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\JARVIS.exe"; Description: "Launch JARVIS V3"; Flags: postinstall nowait skipifsilent

