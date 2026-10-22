; G6 by GAYRAY — portable "setup": unpacks into a folder the user picks. No uninstaller,
; no Programs-list entry, no admin. Delete the folder to remove it. Built by package.ps1.
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{6B0C7E52-9A3F-4F0E-8E1B-6A7E5A0C9B01}
AppName=G6 by GAYRAY
AppVersion={#AppVersion}
AppVerName=G6 by GAYRAY {#AppVersion}
AppPublisher=GAYRAY
AppCopyright=© 2026 GAYRAY
VersionInfoVersion={#AppVersion}.0
VersionInfoCompany=GAYRAY
VersionInfoDescription=G6 by GAYRAY portable setup
VersionInfoProductName=G6 by GAYRAY
DefaultDirName={userdocs}\G6 by GAYRAY
DirExistsWarning=no
DisableProgramGroupPage=yes
Uninstallable=no
CreateUninstallRegKey=no
PrivilegesRequired=lowest
CloseApplications=yes
ShowLanguageDialog=yes
SetupIconFile=..\bin\g6.ico
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
OutputDir=..\dist
OutputBaseFilename=G6byGAYRAY-{#AppVersion}-Setup

[Languages]
Name: "th"; MessagesFile: "compiler:Languages\Thai.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
th.PortableNote=โปรแกรมนี้เป็นแบบพกพา: แตกไฟล์ลงโฟลเดอร์ที่เลือก ไม่ลงทะเบียนกับ Windows · เลิกใช้ได้โดยลบโฟลเดอร์ทิ้ง
en.PortableNote=This is a portable program: it is unpacked into the folder you choose and is not registered with Windows · delete the folder to remove it

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"

[Files]
Source: "..\bin\G6Tool.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userdesktop}\G6 by GAYRAY"; Filename: "{app}\G6Tool.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\G6Tool.exe"; Description: "{cm:LaunchProgram,G6 by GAYRAY}"; Flags: nowait postinstall skipifsilent

[Code]
procedure InitializeWizard;
begin
  WizardForm.SelectDirLabel.Caption := WizardForm.SelectDirLabel.Caption + #13#10#13#10 + CustomMessage('PortableNote');
end;

// first unpack in English: start the program in English too (an existing G6Tool.json is kept as is)
procedure CurStepChanged(CurStep: TSetupStep);
var
  Cfg: String;
begin
  if (CurStep = ssPostInstall) and (ActiveLanguage = 'en') then
  begin
    Cfg := ExpandConstant('{app}\G6Tool.json');
    if not FileExists(Cfg) then
      SaveStringToFile(Cfg, '{"Version":3,"RemapEnabled":true,"Language":"en"}', False);
  end;
end;
