; Установщик BatteryBar (Inno Setup 6). Собирается из tools\release.ps1:
;   ISCC /DAppVersion=0.1.0 installer\BatteryBar.iss
; Ставит программу для текущего пользователя, без прав администратора.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

[Setup]
AppId={{8C4A6E1B-2F3D-4B7A-9E1C-5D6F7A8B9C0D}
AppName=BatteryBar
AppVersion={#AppVersion}
AppVerName=BatteryBar {#AppVersion}
AppPublisher=RonRealiza
AppPublisherURL=https://github.com/RonRealiza/BatteryBar
AppSupportURL=https://github.com/RonRealiza/BatteryBar/issues
AppUpdatesURL=https://github.com/RonRealiza/BatteryBar/releases
DefaultDirName={localappdata}\Programs\BatteryBar
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
OutputDir=..\dist
OutputBaseFilename=BatteryBar-{#AppVersion}-Setup
SetupIconFile=..\assets\BatteryBar.ico
UninstallDisplayIcon={app}\BatteryBar.exe
UninstallDisplayName=BatteryBar
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
ShowLanguageDialog=no
CloseApplications=no

[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
ru.AutostartTask=Запускать BatteryBar вместе с Windows
en.AutostartTask=Start BatteryBar with Windows

[Tasks]
Name: "autostart"; Description: "{cm:AutostartTask}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
#ifndef AppSource
  #define AppSource "..\dist\app"
#endif
Source: "{#AppSource}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\docs\BatteryTray-LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\BatteryBar"; Filename: "{app}\BatteryBar.exe"
Name: "{autodesktop}\BatteryBar"; Filename: "{app}\BatteryBar.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "BatteryBar"; ValueData: """{app}\BatteryBar.exe"""; Tasks: autostart

[Run]
Filename: "{app}\BatteryBar.exe"; Description: "{cm:LaunchProgram,BatteryBar}"; Flags: nowait postinstall skipifsilent
; Тихая установка — это обновление из самой программы: после него запускаем BatteryBar снова.
Filename: "{app}\BatteryBar.exe"; Flags: nowait; Check: WizardSilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/IM BatteryBar.exe /F"; Flags: runhidden; RunOnceId: "StopBatteryBar"

[Code]
// Запущенный BatteryBar держит файлы — закрываем его перед копированием (это значок в трее, окна у него нет).
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM BatteryBar.exe /F', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(500);
  Result := '';
end;

// Автозапуск мог включить и сам BatteryBar в настройках — при удалении убираем его в любом случае.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'BatteryBar');
end;
