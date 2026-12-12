; NET FM 1.0.4
#define AppVersion "1.0.4"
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
OutputBaseFilename=NET-FM-Setup
SetupIconFile=..\netfm.ico
UninstallDisplayIcon={app}\NET-FM.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
[Messages]
FinishedLabel=NET FM установлен.
FinishedLabelNoIcons=NET FM установлен.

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
Source: "prerequisites\MicrosoftEdgeWebview2Setup.exe"; Flags: dontcopy
Source: "..\web-vinyl\*"; DestDir: "{app}\web-vinyl"; Flags: ignoreversion recursesubdirs createallsubdirs
[UninstallDelete]
Type: files; Name: "{app}\playback-clock.log"
Type: files; Name: "{app}\window-geometry.log"
Type: files; Name: "{app}\icy-playback-test.log"
Type: files; Name: "{app}\layout-verification.jsonl"
Type: files; Name: "{app}\copy-verification.log"
Type: files; Name: "{app}\close-debug.log"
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
function InitializeUninstall: Boolean;
var H: THandle; I: Integer; Sent: Boolean;
begin
  Result := True;
  while CheckForMutexes('Local\NetFmWindowsPrototype') do begin
    Sent := False;
    H := OpenEventW(2, False, 'Local\NetFmWindowsExitForUpdate');
    if H <> 0 then begin
      try Sent := SetEvent(H); finally CloseHandle(H); end;
    end;
    if Sent then begin
      for I := 1 to 100 do begin
        if not CheckForMutexes('Local\NetFmWindowsPrototype') then Exit;
        Sleep(100);
      end;
    end;
    if not CheckForMutexes('Local\NetFmWindowsPrototype') then Exit;
    if MsgBox('Не удалось закрыть NET FM. Закройте плеер и нажмите «Повторить».', mbError, MB_RETRYCANCEL) <> IDRETRY then begin
      Result := False; Exit;
    end;
  end;
end;
var DownloadPage: TDownloadWizardPage; ComponentPage: TOutputMarqueeProgressWizardPage;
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

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage('Подготовка NET FM', 'Загружаем необходимые компоненты', nil);
  DownloadPage.ShowBaseNameInsteadOfUrl := True;
  ComponentPage := CreateOutputMarqueeProgressPage('Подготовка NET FM', 'Устанавливаем необходимые компоненты');
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpReady) and not DotNet48Installed then begin
    DownloadPage.Clear;
    DownloadPage.Add('https://download.microsoft.com/download/f/3/a/f3a6af84-da23-40a5-8d1c-49cc10c8e76f/NDP48-x86-x64-AllOS-ENU.exe', 'NDP48-x86-x64-AllOS-ENU.exe', '0a3a390c47e639d0f7fc65b21195fee6b7f65b066f80f70c60fab191d14b7e40');
    DownloadPage.Show;
    try
      try
        DownloadPage.Download;
      except
        if not DownloadPage.AbortedByUser then MsgBox('Не удалось загрузить .NET Framework. Проверьте подключение к интернету и повторите попытку.', mbError, MB_OK);
        Result := False;
      end;
    finally
      DownloadPage.Hide;
    end;
  end;
end;

function InstallPrerequisite(const FileName, Params, Name: String; Elevate, Bundled: Boolean): Boolean;
var ResultCode: Integer; Verb: String;
begin
  ResultCode := -1;
  if Bundled then ExtractTemporaryFile(FileName);
  if Elevate then Verb := 'runas' else Verb := 'open';
  ComponentPage.SetText('Устанавливаем ' + Name, 'Пожалуйста, подождите');
  ComponentPage.Show;
  try
    ComponentPage.Animate;
    Result := ShellExec(Verb, ExpandConstant('{tmp}\') + FileName, Params, '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  finally
    ComponentPage.Hide;
  end;
  if Result then begin
    if ResultCode = 3010 then begin
      MsgBox('Для завершения установки ' + Name + ' перезагрузите компьютер и повторите установку NET FM.', mbInformation, MB_OK);
      Result := False;
    end else Result := ResultCode = 0;
  end;
  if not Result and (ResultCode <> 3010) then
    MsgBox('Не удалось установить ' + Name + '. NET FM не установлен. Проверьте подключение к интернету и повторите попытку.', mbError, MB_OK);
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
    Success := InstallPrerequisite('NDP48-x86-x64-AllOS-ENU.exe', '/q /norestart', '.NET Framework', True, False) and DotNet48Installed;
  if Success and not WebViewRuntimeInstalled then
    Success := InstallPrerequisite('MicrosoftEdgeWebview2Setup.exe', '/silent /install', 'WebView2 Runtime', False, True) and WebViewRuntimeInstalled;
  if not Success then
    Result := 'NET FM не установлен. Проверьте необходимые компоненты и повторите попытку.';
end;
