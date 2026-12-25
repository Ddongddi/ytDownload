#ifndef AppExe
  #define AppExe "build\ytDownload.exe"
#endif

[Setup]
AppId=ytDownload
AppName=ytDownload
AppVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\ytDownload
DefaultGroupName=ytDownload
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=dist
OutputBaseFilename=ytDownload-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\ytDownload.exe
CloseApplications=yes

[Languages]
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "{#AppExe}"; DestDir: "{app}"; DestName: "ytDownload.exe"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\ytDownload"; Filename: "{app}\ytDownload.exe"

[Run]
Filename: "{app}\ytDownload.exe"; Parameters: "--updated"; Flags: nowait; Check: IsUpdate
Filename: "{app}\ytDownload.exe"; Parameters: "--setup"; Description: "다운로드 도구 확인 및 ytDownload 실행"; Flags: postinstall nowait skipifsilent

[Code]
function IsUpdate(): Boolean;
begin
  Result := ExpandConstant('{param:UPDATE|0}') = '1';
end;

function InitializeSetup(): Boolean;
begin
  Result := IsDotNetInstalled(net48, 0);
  if not Result then
    MsgBox('Microsoft .NET Framework 4.8 이상을 설치한 후 다시 실행하세요.', mbError, MB_OK);
end;
