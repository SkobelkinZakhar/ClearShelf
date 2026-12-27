[Setup]
AppId=ClearShelf.Windows
AppName=ClearShelf
AppVersion=0.26.0
DefaultDirName={localappdata}\Programs\ClearShelf
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
WizardStyle=modern
SetupIconFile=logo.ico
OutputDir=setup-output
OutputBaseFilename=ClearShelf-Setup
UninstallDisplayIcon={app}\ClearShelf.exe
DisableProgramGroupPage=yes
ChangesAssociations=yes
CloseApplications=no
[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
[Files]
Source: "bin\Release\net8.0-windows10.0.18362.0\win-x64\publish\ClearShelf.exe"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{autoprograms}\ClearShelf"; Filename: "{app}\ClearShelf.exe"
Name: "{autodesktop}\ClearShelf"; Filename: "{app}\ClearShelf.exe"
[Registry]
Root: HKCU; Subkey: "Software\Classes\clearshelf"; ValueType: string; ValueData: "URL:ClearShelf"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\clearshelf"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\clearshelf\shell\open\command"; ValueType: string; ValueData: """{app}\ClearShelf.exe"" --manage"
[Run]
Filename: "{app}\ClearShelf.exe"; Description: "Запустить ClearShelf"; Flags: nowait postinstall skipifsilent
[Code]
function NeedRuntime(Name: String): Boolean;
var Versions: TArrayOfString; I: Integer;
begin
  Result := True;
  if RegGetValueNames(HKLM64,'SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\'+Name,Versions) then
    for I := 0 to GetArrayLength(Versions)-1 do
      if Pos('8.0.',Versions[I])=1 then begin Result:=False; exit; end;
end;

function InstallRuntime(Url,FileName,Hash: String): Boolean;
var Code: Integer;
begin
  Result:=False;
  DownloadTemporaryFile(Url,FileName,Hash,nil);
  if Exec(ExpandConstant('{tmp}\')+FileName,'/install /passive /norestart','',SW_SHOW,ewWaitUntilTerminated,Code) then
    Result := (Code=0) or (Code=3010);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var Desktop, Asp: Boolean;
begin
  Result := '';
  Desktop:=NeedRuntime('Microsoft.WindowsDesktop.App');
  Asp:=NeedRuntime('Microsoft.AspNetCore.App');
  if not (Desktop or Asp) then exit;
  Result:='Для запуска нужны среды .NET 8 Desktop и ASP.NET Core x64.';
  if WizardSilent then exit;
  if MsgBox('Загрузить и установить недостающие компоненты .NET 8 с сайта Microsoft? Windows может запросить права администратора.',mbConfirmation,MB_YESNO)<>IDYES then exit;
  try
    if Desktop then
      if not InstallRuntime('{#DesktopUrl}','desktop8.exe','{#DesktopHash}') then exit;
    if Asp then
      if not InstallRuntime('{#AspUrl}','asp8.exe','{#AspHash}') then exit;
    Result:='';
  except
    Result:=GetExceptionMessage;
  end;
end;
