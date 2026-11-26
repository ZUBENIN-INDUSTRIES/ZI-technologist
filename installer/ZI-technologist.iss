; Установщик ZI-technologist (Inno Setup 6). Сборка:  .\publish.ps1 -Installer
; или вручную: ISCC.exe /DSourceDir=<папка с exe> installer\ZI-technologist.iss
; Файл — в UTF-8 с BOM (нужен для русских строк).

#ifndef AppVersion
  #define AppVersion "0.2.4-alpha"
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\ZI-technologist"
#endif

#define AppName "ZI-technologist"
#define AppExe  "ZI-technologist.exe"

[Setup]
AppId={{6E1B7C52-3B1F-4C0E-9D5A-5A1F2E7B9C41}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=ZUBENIN INDUSTRIES
AppCopyright=Developed by ZUBENIN INDUSTRIES · GPL-3.0-only
DefaultDirName={autopf}\ZI-technologist
DefaultGroupName={#AppName}
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
SetupIconFile=ZI-technologist.ico
OutputBaseFilename=ZI-technologist-Setup-{#AppVersion}
OutputDir=..\dist
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
PrivilegesRequired=admin
WizardStyle=modern
LicenseFile=..\LICENSE
DisableProgramGroupPage=yes
ChangesAssociations=yes

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Ярлыки:"
Name: "assoc"; Description: "Открывать файлы .zit в {#AppName}"; GroupDescription: "Файлы:"

[Files]
Source: "{#SourceDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\README.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "ZI-technologist.ico"; DestDir: "{app}"; Flags: ignoreversion
; Помощник ИИ-агента: zitagent.exe + скилл (промт «Сервис → Справка → Промт для ИИ-агента» ссылается на {app}\agent)
Source: "{#SourceDir}\agent\*"; DestDir: "{app}\agent"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\Удалить {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
Root: HKA; Subkey: "Software\Classes\.zit"; ValueType: string; ValueData: "ZITechnologist.Process"; Flags: uninsdeletevalue; Tasks: assoc
Root: HKA; Subkey: "Software\Classes\ZITechnologist.Process"; ValueType: string; ValueData: "Технологический процесс ZI-technologist"; Flags: uninsdeletekey; Tasks: assoc
Root: HKA; Subkey: "Software\Classes\ZITechnologist.Process\DefaultIcon"; ValueType: string; ValueData: "{app}\ZI-technologist.ico"; Tasks: assoc
Root: HKA; Subkey: "Software\Classes\ZITechnologist.Process\shell\open\command"; ValueType: string; ValueData: """{app}\{#AppExe}"" ""%1"""; Tasks: assoc

[Run]
Filename: "{app}\{#AppExe}"; Description: "Запустить {#AppName}"; Flags: nowait postinstall skipifsilent

