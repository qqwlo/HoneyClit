#define Product "Honey Clit"
#ifdef CheckBuild
  #define Folder "HoneyClit\PackageTest"
  #define Identity "HoneyClit.PackageTest"
#else
  #define Folder "HoneyClit\Client"
  #define Identity "HoneyClit.Client"
#endif
[Setup]
AppId={#Identity}
AppName={#Product}
AppVersion=1.17-beta
VersionInfoVersion=1.17.0.0
DefaultDirName={localappdata}\Programs\{#Folder}
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UsePreviousAppDir=no
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
DisableFinishedPage=yes
UninstallDisplayIcon={app}\Honey Clit.exe
SetupIconFile=..\Honey.ico
OutputDir=..\build\payload
OutputBaseFilename={#Identity}
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=no
RestartApplications=no
SetupMutex=Local\{#Identity}.Setup
#ifndef CheckBuild
AppMutex=Local\HoneyClit.Instance
#endif
MinVersion=10.0
[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
[Files]
Source: "..\build\installer\Honey Clit.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\installer\sing-box.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\installer\libcronet.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\installer\HoneyWarp.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\installer\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\installer\GPL-3.0.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\installer\LICENSE-Warp.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\installer\LICENSE-Flowseal.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "Readme.txt"; DestDir: "{app}"; Flags: ignoreversion
#ifndef CheckBuild
[Tasks]
Name: "desktop"; Description: "Ярлык на рабочем столе"; Flags: unchecked
[Icons]
Name: "{userprograms}\Honey Clit"; Filename: "{app}\Honey Clit.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\Honey Clit"; Filename: "{app}\Honey Clit.exe"; WorkingDir: "{app}"; Tasks: desktop; Check: CanMakeShortcut
[Code]
function CanMakeShortcut: Boolean;
begin
  Result := not FileExists(ExpandConstant('{userdesktop}\Honey Clit.lnk'));
end;
procedure CurUninstallStepChanged(Step: TUninstallStep);
var Value: String;
begin
  if (Step = usUninstall) and RegQueryStringValue(HKCU,'Software\Microsoft\Windows\CurrentVersion\Run','Honey Clit',Value) then
    if CompareText(Value,ExpandConstant('"{app}\Honey Clit.exe"')) = 0 then
      RegDeleteValue(HKCU,'Software\Microsoft\Windows\CurrentVersion\Run','Honey Clit');
end;
#endif
