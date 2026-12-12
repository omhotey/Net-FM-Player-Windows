; NET FM 1.0. Проверки выпуска выполняются отдельно.
#define AppVersion "1.0.5"
[Setup]
AppId={{FD38A08E-1E08-46E8-B176-DF511E568655}
AppName=NET FM
AppVersion={#AppVersion}
AppPublisher=NET-FM RADIO
AppPublisherURL=https://net-fm.ru
DefaultDirName={localappdata}\Programs\NET FM
DefaultGroupName=NET FM
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=no
OutputDir=output
OutputBaseFilename=NET-FM-Offline-Setup
SetupIconFile=..\netfm.ico
UninstallDisplayIcon={app}\NET-FM.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
[Files]
Source: "..\NET-FM-ICY-candidate.exe"; DestDir: "{app}"; DestName: "NET-FM.exe"; Flags: ignoreversion
Source: "..\UpdateRunner.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Microsoft.Web.WebView2.Core.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Microsoft.Web.WebView2.Wpf.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\WebView2Loader.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\netfm.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\docs\WebView2-LICENSE.txt"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\..\docs\WebView2-NOTICE.txt"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\LegacyClose.exe"; Flags: dontcopy
Source: "prerequisites\MicrosoftEdgeWebView2RuntimeInstallerX64.exe"; Flags: dontcopy
Source: "prerequisites\NDP48-x86-x64-AllOS-ENU.exe"; Flags: dontcopy
Source: "..\web-vinyl\*"; DestDir: "{app}\web-vinyl"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\NET FM"; Filename: "{app}\NET-FM.exe"
[Run]
Filename: "{app}\NET-FM.exe"; Flags: nowait skipifdoesntexist skipifnotsilent; Check: PlayerWasRunning
Filename: "{app}\NET-FM.exe"; Description: "Запустить радио"; Flags: nowait postinstall skipifsilent

[Code]
var WasRunning: Boolean;
function OpenEventW(Access: Cardinal; InheritHandle: Boolean; Name: String): THandle; external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(Handle: THandle): Boolean; external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): Boolean; external 'CloseHandle@kernel32.dll stdcall';
function PlayerWasRunning: Boolean;
begin
  Result := WasRunning;
end;

function ClosePlayerForUpdate: Boolean;
var H: THandle; I, ExitCode: Integer; Sent: Boolean;
begin
  Result := True;
  while CheckForMutexes('Local\NetFmWindowsPrototype') do begin
    WasRunning := True; Sent := False;
    H := OpenEventW(2, False, 'Local\NetFmWindowsExitForUpdate');
    if H <> 0 then begin
      try Sent := SetEvent(H); finally CloseHandle(H); end;
    end else begin
      ExtractTemporaryFile('LegacyClose.exe');
      if Exec(ExpandConstant('{tmp}\LegacyClose.exe'), AddQuotes(ExpandConstant('{app}\NET-FM.exe')), '', SW_HIDE, ewWaitUntilTerminated, ExitCode) then
        Sent := ExitCode = 0;
    end;
    if Sent then begin
      for I := 1 to 100 do begin
        if not CheckForMutexes('Local\NetFmWindowsPrototype') then Exit;
        Sleep(100);
      end;
    end;
    if not CheckForMutexes('Local\NetFmWindowsPrototype') then Exit;
    if WizardSilent then begin Result := False; Exit; end;
    if MsgBox('Не удалось закрыть NET FM. Закройте плеер и нажмите «Повторить».', mbError, MB_RETRYCANCEL) <> IDRETRY then begin
      Result := False; Exit;
    end;
  end;
end;
function WebViewRuntimeInstalled: Boolean;
var Version: String;
begin
  Result := (RegQueryStringValue(HKLM32, 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0'));
  if not Result then
    Result := (RegQueryStringValue(HKCU, 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0'));
end;

function DotNet48Installed: Boolean;
var Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM32, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= 528040);
end;

function InstallPrerequisite(const FileName, Params, Name: String; Elevate: Boolean): Boolean;
var ResultCode: Integer; Verb: String;
begin
  ResultCode := -1;
  ExtractTemporaryFile(FileName);
  if Elevate then Verb := 'runas' else Verb := 'open';
  Result := ShellExec(Verb, ExpandConstant('{tmp}\') + FileName, Params, '', SW_SHOW, ewWaitUntilTerminated, ResultCode);
  if Result then begin
    if ResultCode = 3010 then begin
      MsgBox('Компонент ' + Name + ' установлен. Перезагрузите компьютер и повторите установку NET FM.', mbInformation, MB_OK);
      Result := False;
    end else Result := ResultCode = 0;
  end;
  if not Result and (ResultCode <> 3010) then
    MsgBox('Не удалось установить компонент ' + Name + '. Установка NET FM остановлена.', mbError, MB_OK);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var Success: Boolean;
begin
  Result := '';
  Success := True;
  if not ClosePlayerForUpdate then begin
    Result := 'Не удалось закрыть работающий NET FM. Закройте плеер и повторите установку.';
    Exit;
  end;
  if not DotNet48Installed then
    Success := InstallPrerequisite('NDP48-x86-x64-AllOS-ENU.exe', '/q /norestart', '.NET Framework', True) and DotNet48Installed;
  if Success and not WebViewRuntimeInstalled then
    Success := InstallPrerequisite('MicrosoftEdgeWebView2RuntimeInstallerX64.exe', '/silent /install', 'WebView2 Runtime', False) and WebViewRuntimeInstalled;
  if not Success then
    Result := 'NET FM не установлен. Проверьте необходимые компоненты и повторите попытку.';
end;
