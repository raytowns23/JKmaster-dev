#ifndef PayloadDir
  #define PayloadDir "..\artifacts\installer\payload"
#endif
#ifndef AppVersion
  #define AppVersion "1.1.0"
#endif
#ifdef TestRoot
  #define RegistryPath "Software\JKplayer\InstallerTest"
  #define AppIdentity "JKplayer.Desktop.Test"
#else
  #define RegistryPath "Software\JKplayer\Installer"
  #define AppIdentity "JKplayer.Desktop"
#endif

[Setup]
AppId={#AppIdentity}
AppName=JKplayer
AppVersion={#AppVersion}
AppPublisher=JKplayer
DefaultDirName={code:GetDefaultDir}
DisableDirPage=no
DisableProgramGroupPage=yes
DisableWelcomePage=yes
DefaultGroupName=JKplayer
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
AppMutex=Local\JKplayer.Desktop
CloseApplications=no
RestartApplications=no
Uninstallable=yes
CreateUninstallRegKey=no
UninstallFilesDir={app}
UninstallDisplayIcon={app}\JKplayer.exe
SetupIconFile=..\JKplayer\Assets\JKplayer.ico
OutputDir=..\dist\installer
OutputBaseFilename=Setup
#ifdef TestRoot
Compression=none
SolidCompression=no
#else
Compression=lzma2/normal
SolidCompression=yes
#endif
WizardStyle=modern
ShowLanguageDialog=no
AllowNoIcons=no
UsePreviousAppDir=no
UsePreviousTasks=yes
VersionInfoDescription=JKplayer 安装程序

[Languages]
Name: "zh"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "在桌面创建快捷方式"

[Files]
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
#ifdef TestRoot
Name: "{#TestRoot}\Desktop\JKplayer"; Filename: "{app}\JKplayer.exe"; WorkingDir: "{app}"; Tasks: desktopicon; IconFilename: "{app}\JKplayer.exe"
Name: "{#TestRoot}\Programs\JKplayer"; Filename: "{app}\JKplayer.exe"; WorkingDir: "{app}"; IconFilename: "{app}\JKplayer.exe"
#else
Name: "{userdesktop}\JKplayer"; Filename: "{app}\JKplayer.exe"; WorkingDir: "{app}"; Tasks: desktopicon; IconFilename: "{app}\JKplayer.exe"
Name: "{userprograms}\JKplayer"; Filename: "{app}\JKplayer.exe"; WorkingDir: "{app}"; IconFilename: "{app}\JKplayer.exe"
#endif
Name: "{app}\uninstall"; Filename: "{uninstallexe}"; WorkingDir: "{app}"; Comment: "卸载 JKplayer"

[Registry]
Root: HKCU; Subkey: "{#RegistryPath}"; ValueType: string; ValueName: "InstallDir"; ValueData: "{app}"; Flags: uninsdeletekeyifempty uninsdeletevalue

[Run]
Filename: "{app}\JKplayer.exe"; Description: "启动 JKplayer"; Flags: nowait postinstall skipifsilent

[Code]
function GetDefaultDir(Param: String): String;
begin
  if not RegQueryStringValue(HKCU, '{#RegistryPath}', 'InstallDir', Result) then
    Result := ExpandConstant('{localappdata}\Programs\JKplayer');
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Folder: String;
begin
  Result := True;
  if CurPageID = wpSelectDir then begin
    Folder := RemoveBackslashUnlessRoot(ExpandFileName(WizardDirValue));
    if (Length(Folder) <= 3) or
       (CompareText(Folder, ExpandConstant('{win}')) = 0) or
       (CompareText(Folder, ExpandConstant('{sys}')) = 0) then begin
      MsgBox('请选择专门用于 JKplayer 的文件夹。', mbError, MB_OK);
      Result := False;
    end;
  end;
end;

