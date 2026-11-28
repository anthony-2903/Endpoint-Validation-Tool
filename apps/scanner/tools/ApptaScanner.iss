; Inno Setup installer for Appta Scanner.
; Build after running: python build.py
; Silent install for Intune: ApptaScanner-1.6.16-Setup.exe /VERYSILENT /NORESTART

#define MyAppName "Appta Scanner"
#define MyAppVersion "1.6.16"
#define MyAppPublisher "APPTA"
#define MyAppExeName "ApptaScanner.exe"

[Setup]
AppId={{B6F46A5C-80C0-4EF3-8D7C-113936B1A1C2}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\Appta Scanner
DefaultGroupName=Appta Scanner
DisableProgramGroupPage=yes
OutputDir=..\..\..\artifacts\scanner\installers
OutputBaseFilename=ApptaScanner-{#MyAppVersion}-Setup
Compression=lzma2
SolidCompression=yes
PrivilegesRequired=admin
ArchitecturesInstallIn64BitMode=x64compatible
SetupIconFile=..\resources\APPTA.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
WizardStyle=modern

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
Source: "..\releases\ApptaScanner.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Baseline.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Appta Scanner"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\Appta Scanner"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Crear acceso directo en el escritorio"; GroupDescription: "Accesos directos:"; Flags: unchecked

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Abrir Appta Scanner"; Flags: nowait postinstall skipifsilent
