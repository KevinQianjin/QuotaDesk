#ifndef AppVersion
  #error Pass /DAppVersion=X.Y.Z to ISCC.
#endif
#define Product "QuotaDesk"
#define ProductId "QuotaDesk.Windows.x64"
#define Binary "payload\QuotaDesk.exe"
[Setup]
AppId={#ProductId}
AppName={#Product}
AppVersion={#AppVersion}
AppVerName=QuotaDesk {#AppVersion}
AppPublisher=CHEN Qianjin
AppPublisherURL=https://github.com/KevinQianjin/QuotaDesk
AppUpdatesURL=https://github.com/KevinQianjin/QuotaDesk/releases
DefaultDirName={localappdata}\Programs\QuotaDesk
UsePreviousAppDir=yes
AllowRootDirectory=no
AllowNetworkDrive=no
AllowUNCPath=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
UninstallDisplayIcon={app}\QuotaDesk.exe
UninstallDisplayName=QuotaDesk
UninstallFilesDir={app}\Maintenance
AppMutex=Local\QuotaDesk.Desktop.4
CloseApplications=no
RestartApplications=no
VersionInfoVersion={#GetVersionNumbersString(Binary)}
VersionInfoProductName=QuotaDesk
VersionInfoDescription=QuotaDesk Setup
SetupIconFile=quota.ico
OutputBaseFilename=QuotaDesk-{#AppVersion}-Setup
OutputDir=output
Compression=lzma/fast
SolidCompression=yes
WizardStyle=modern
DisableWelcomePage=yes
DisableDirPage=auto
DisableProgramGroupPage=yes
DisableReadyPage=no
DisableReadyMemo=yes
DisableFinishedPage=yes
ShowLanguageDialog=auto
LanguageDetectionMethod=none

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "zhTW"; MessagesFile: "compiler:Default.isl"

[LangOptions]
zhTW.LanguageName=繁體中文
zhTW.LanguageID=$0404
zhTW.DialogFontName=Microsoft JhengHei UI

[Messages]
en.WizardSelectDir=Installation folder
en.SelectDirDesc=Where should [name] be installed?
en.SelectDirLabel3=Choose a local folder you can write to.
en.SelectDirBrowseLabel=Keep the default, type a path or click Browse. Your settings and projects stay in place.
zhTW.WizardSelectDir=安裝位置
zhTW.SelectDirDesc=要將 [name] 安裝在哪裡？
zhTW.SelectDirLabel3=請選擇您有寫入權限的本機資料夾。
zhTW.SelectDirBrowseLabel=可沿用預設位置、輸入路徑或按「瀏覽」選擇資料夾。設定與專案會留在原處。
zhTW.ButtonOK=確定
zhTW.ButtonBrowse=瀏覽…
zhTW.ButtonWizardBrowse=瀏覽…
zhTW.ButtonNewFolder=新增資料夾
zhTW.BrowseDialogTitle=選擇安裝資料夾
zhTW.BrowseDialogLabel=選擇資料夾，然後按「確定」。
zhTW.DiskSpaceGBLabel=至少需要 [gb] GB 可用空間。
zhTW.DiskSpaceMBLabel=至少需要 [mb] MB 可用空間。
zhTW.CannotInstallToNetworkDrive=請選擇本機磁碟，無法安裝至網路磁碟機。
zhTW.CannotInstallToUNCPath=請選擇本機磁碟，無法安裝至網路路徑。
zhTW.InvalidPath=請輸入包含磁碟代號的完整資料夾路徑，例如 D:\Apps\QuotaDesk。
zhTW.InvalidDrive=無法存取所選磁碟，請選擇其他本機磁碟。
zhTW.DirNameTooLong=資料夾名稱或路徑太長。
zhTW.InvalidDirName=資料夾名稱無效。
zhTW.BadDirName32=資料夾名稱不能包含以下字元%n%n%1
zhTW.DirExistsTitle=資料夾已存在
zhTW.DirExists=資料夾已存在。確定要安裝到這個位置嗎？%n%n%1
zhTW.DirDoesntExistTitle=建立資料夾
zhTW.DirDoesntExist=要建立以下資料夾嗎？%n%n%1
zhTW.ErrorCreatingDir=無法建立資料夾「%1」
zhTW.DiskSpaceWarningTitle=可用空間不足
zhTW.DiskSpaceWarning=安裝至少需要 %1 KB，所選磁碟只剩 %2 KB。%n%n要繼續嗎？
en.WizardReady=QuotaDesk  {#AppVersion}
zhTW.WizardReady=QuotaDesk  {#AppVersion}
en.ReadyLabel1=Windows x64   ·   Current user
zhTW.ReadyLabel1=Windows x64   ·   目前使用者
zhTW.SetupWindowTitle=安裝 %1
zhTW.SetupAppTitle=安裝
zhTW.UninstallAppTitle=移除
zhTW.SetupAppRunningError=請先在系統匣結束 %1，再按「確定」繼續安裝。
zhTW.UninstallAppRunningError=請先在系統匣結束 %1，再按「確定」繼續移除。
zhTW.StatusCreateDirs=正在建立程式資料夾…
zhTW.StatusSavingUninstall=正在儲存移除資訊…
zhTW.StatusRollback=正在還原檔案…
zhTW.StatusRunProgram=正在啟動程式…
zhTW.ButtonInstall=安裝
zhTW.ButtonCancel=取消
zhTW.ButtonBack=上一步
zhTW.ButtonNext=下一步
zhTW.WizardInstalling=正在安裝
zhTW.InstallingLabel=正在安裝 %1，請稍候。
zhTW.StatusExtractFiles=正在安裝應用程式…
zhTW.StatusCreateIcons=正在建立捷徑…
zhTW.StatusCreateRegistryEntries=正在儲存偏好設定…
zhTW.StatusFinishingInstallation=即將完成…
zhTW.UninstallAppFullTitle=移除 %1
zhTW.ConfirmUninstall=要移除 %1 嗎？預設會保留您的資料。
en.ConfirmUninstall=Remove %1 from this computer? Your data is kept by default.
zhTW.UninstalledAll=%1 已移除。
zhTW.UninstallStatusLabel=正在移除 %1，請稍候。
zhTW.UninstalledMost=已移除 %1。尚有部分檔案無法移除，請確認檔案是否仍在使用。
zhTW.ExitSetupTitle=結束安裝
zhTW.ExitSetupMessage=安裝尚未完成。確定要離開嗎？

[Files]
Source: "payload\QuotaDesk.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "payload\WebView2Loader.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "payload\Microsoft.Web.WebView2.Core.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "payload\Microsoft.Web.WebView2.WinForms.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "payload\Tools\AntigravityCheck.exe"; DestDir: "{app}\Tools"; Flags: ignoreversion
Source: "payload\Help\LICENSE"; DestDir: "{app}\Help"; Flags: ignoreversion
Source: "payload\Help\Quick-start.txt"; DestDir: "{app}\Help"; Flags: ignoreversion
Source: "payload\Help\Model-Inspector.md"; DestDir: "{app}\Help"; Flags: ignoreversion
Source: "payload\Help\THIRD-PARTY.txt"; DestDir: "{app}\Help"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\QuotaDesk"; Filename: "{app}\QuotaDesk.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\QuotaDesk"; Filename: "{app}\QuotaDesk.exe"; WorkingDir: "{app}"; Check: WantDesktop

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "QuotaDesk"; ValueData: """{app}\QuotaDesk.exe"""; Flags: uninsdeletevalue; Check: WantStartup
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "QuotaDesk"; Flags: deletevalue; Check: RemoveStartup

[Run]
Filename: "{app}\QuotaDesk.exe"; Parameters: "--language={language}"; WorkingDir: "{app}"; Flags: nowait skipifsilent

[Code]
const
  WebKey = 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#ProductId}_is1';
  StartupKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  NetKey = 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full';
var
  DesktopBox, StartupBox: TNewCheckBox;
  ActionTitle, ActionBody: TNewStaticText;
  Destination: TNewEdit;
  InstalledDir, StartupCommand: String;
  WebMissing, Success, HasBackup: Boolean;
  Previous: TStringList;
  WasDesktop: Boolean;

function L(En, Zh: String): String;
begin
  if ActiveLanguage = 'zhTW' then Result := Zh else Result := En;
end;

function HasWebView(Root: Integer): Boolean;
var S: String;
begin
  Result := RegQueryStringValue(Root, WebKey, 'pv', S) and (S <> '') and (S <> '0.0.0.0');
end;

function InitializeSetup(): Boolean;
var Release: Cardinal; Code, I: Integer;
begin
  Result := False;
  if not RegQueryDWordValue(HKLM64, NetKey, 'Release', Release) or (Release < 461808) then begin
    if SuppressibleMsgBox(L('QuotaDesk needs .NET Framework 4.7.2 or later. Open the Microsoft download page?',
        '需要 .NET Framework 4.7.2 或更新版本。要開啟 Microsoft 下載頁面嗎？'), mbInformation, MB_YESNO, IDNO) = IDYES then
      ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet-framework', '', '', SW_SHOWNORMAL, ewNoWait, Code);
    exit;
  end;
  if ExpandConstant('{param:UPDATE|0}') = '1' then
    for I := 1 to 120 do begin
      if not CheckForMutexes('Local\QuotaDesk.Desktop.4') then break;
      Sleep(125);
    end;
  WebMissing := not (HasWebView(HKLM32) or HasWebView(HKCU32));
  Result := True;
end;

function WantDesktop(): Boolean;
begin Result := DesktopBox.Checked; end;
function WantStartup(): Boolean;
begin Result := StartupBox.Checked and StartupBox.Enabled; end;
function RemoveStartup(): Boolean;
begin Result := (not StartupBox.Checked) and StartupBox.Enabled; end;

procedure RuntimeLink(Sender: TObject);
var Code: Integer;
begin
  ShellExec('open', 'https://developer.microsoft.com/microsoft-edge/webview2/', '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

procedure InitializeWizard();
var Link: TNewButton;
begin
  WasDesktop := GetPreviousData('DesktopShortcut', '0') = '1';
  RegQueryStringValue(HKCU, UninstallKey, 'InstallLocation', InstalledDir);
  RegQueryStringValue(HKCU, StartupKey, 'QuotaDesk', StartupCommand);
  with WizardForm do begin
    WizardSmallBitmapImage.Visible := False;
    ActionTitle := TNewStaticText.Create(WizardForm);
    ActionTitle.Parent := ReadyPage;
    ActionTitle.AutoSize := False;
    ActionTitle.SetBounds(0, 0, ReadyPage.ClientWidth, ScaleY(34));
    ActionTitle.Font.Size := 15;
    ActionTitle.Font.Style := [fsBold];
    ActionTitle.Font.Color := $00AC5722;
    ActionBody := TNewStaticText.Create(WizardForm);
    ActionBody.Parent := ReadyPage;
    ActionBody.AutoSize := False;
    ActionBody.WordWrap := True;
    ActionBody.SetBounds(0, ScaleY(36), ReadyPage.ClientWidth, ScaleY(41));
    Destination := TNewEdit.Create(WizardForm);
    Destination.Parent := ReadyPage;
    Destination.ReadOnly := True;
    Destination.SetBounds(0, ScaleY(78), ReadyPage.ClientWidth, ScaleY(24));
    DesktopBox := TNewCheckBox.Create(WizardForm);
    DesktopBox.Parent := ReadyPage;
    DesktopBox.SetBounds(0, ScaleY(110), ReadyPage.ClientWidth, ScaleY(24));
    DesktopBox.Caption := L('Add a desktop shortcut', '建立桌面捷徑');
    DesktopBox.Checked := WasDesktop and FileExists(ExpandConstant('{userdesktop}\QuotaDesk.lnk'));
    DesktopBox.Enabled := WasDesktop or not FileExists(ExpandConstant('{userdesktop}\QuotaDesk.lnk'));
    StartupBox := TNewCheckBox.Create(WizardForm);
    StartupBox.Parent := ReadyPage;
    StartupBox.SetBounds(0, ScaleY(139), ReadyPage.ClientWidth, ScaleY(24));
    StartupBox.Caption := L('Open QuotaDesk when I sign in', '登入 Windows 時開啟 QuotaDesk');
    if WebMissing then begin
      Link := TNewButton.Create(WizardForm);
      Link.Parent := ReadyPage;
      Link.SetBounds(0, ScaleY(177), ReadyPage.ClientWidth, ScaleY(30));
      Link.Caption := L('Classic view available  /  Get WebView2 for Glass', '可使用經典介面  /  下載 WebView2 啟用玻璃介面');
      Link.OnClick := @RuntimeLink;
    end;
  end;
end;

function DestinationError(Dir: String): String;
var Profile: String;
begin
  Result := '';
  Dir := AddBackslash(ExpandFileName(Dir));
  Profile := AddBackslash(ExpandConstant('{localappdata}\QuotaDesk'));
  if (CompareText(Copy(Dir, 1, Length(Profile)), Profile) = 0) or
     (CompareText(Copy(Profile, 1, Length(Dir)), Dir) = 0) then
    Result := L('Choose an application folder separate from your QuotaDesk data.',
      '請另外選擇程式資料夾，與 QuotaDesk 個人資料分開存放。')
  else if (InstalledDir <> '') and (CompareText(Dir, AddBackslash(InstalledDir)) <> 0) then
    Result := L('To move QuotaDesk, uninstall it in Windows Settings, keep your data and run Setup again.',
      '若要變更位置，請先從 Windows 設定移除 QuotaDesk，保留資料後再重新安裝。');
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var Problem: String;
begin
  Result := True;
  if CurPageID <> wpSelectDir then exit;
  Problem := DestinationError(WizardDirValue);
  if Problem <> '' then begin
    SuppressibleMsgBox(Problem, mbError, MB_OK, IDOK);
    Result := False;
  end;
end;

procedure RefreshDestination(Dir: String);
var Exe, OldVersion: String;
begin
  Exe := AddBackslash(Dir) + 'QuotaDesk.exe';
  if Destination.Text <> Dir then begin
    Destination.Text := Dir;
    if StartupCommand <> '' then begin
      StartupBox.Checked := CompareText(StartupCommand, '"' + Exe + '"') = 0;
      StartupBox.Enabled := StartupBox.Checked;
    end;
  end;
  if (InstalledDir <> '') or FileExists(Exe) then begin
    if GetVersionNumbersString(Exe, OldVersion) and (OldVersion <> '{#GetVersionNumbersString(Binary)}') then begin
      ActionTitle.Caption := L('Update QuotaDesk', '更新 QuotaDesk');
      WizardForm.NextButton.Caption := L('Update', '更新');
    end else begin
      ActionTitle.Caption := L('Repair QuotaDesk', '修復 QuotaDesk');
      WizardForm.NextButton.Caption := L('Repair', '修復');
    end;
  end else begin
    ActionTitle.Caption := L('Install QuotaDesk', '安裝 QuotaDesk');
    WizardForm.NextButton.Caption := L('Install', '安裝');
  end;
  if InstalledDir <> '' then
    ActionBody.Caption := L('Using your current folder. To move, uninstall, keep your data and run Setup again.',
      '沿用原安裝位置。如需搬移，請先移除程式並保留資料，再重新安裝。')
  else
    ActionBody.Caption := L('Installing for your Windows account. Select Back to change the folder.',
      '只安裝至目前的 Windows 帳戶。按「上一步」可變更安裝位置。');
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpReady then begin
    { Setup regenerates the standard summary on each visit, including after Back. }
    WizardForm.ReadyLabel.Visible := False;
    RefreshDestination(WizardDirValue);
  end;
end;

procedure Backup(Name: String);
var FilePath, CopyPath: String;
begin
  FilePath := ExpandConstant('{app}\') + Name;
  if not FileExists(FilePath) then exit;
  CopyPath := ExpandConstant('{tmp}\previous-') + IntToStr(Previous.Count);
  if not FileCopy(FilePath, CopyPath, False) then RaiseException(L('Cannot back up ', '無法備份 ') + Name);
  Previous.Add(FilePath);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  { Silent installs and /DIR overrides must pass the same destination checks. }
  Result := DestinationError(ExpandConstant('{app}'));
  if Result <> '' then exit;
  RefreshDestination(ExpandConstant('{app}'));
  if (InstalledDir = '') and not FileExists(ExpandConstant('{app}\QuotaDesk.exe')) then exit;
  Previous := TStringList.Create;
  try
    Backup('QuotaDesk.exe');
    Backup('Microsoft.Web.WebView2.Core.dll');
    Backup('Microsoft.Web.WebView2.WinForms.dll');
    Backup('WebView2Loader.dll');
    Backup('Tools\AntigravityCheck.exe');
    Backup('Help\LICENSE');
    Backup('Help\Model-Inspector.md');
    Backup('Help\THIRD-PARTY.txt');
    Backup('Help\Quick-start.txt');
    HasBackup := True;
  except
    Result := GetExceptionMessage;
    Previous.Free;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssDone then begin
    Success := True;
    if (not WantDesktop) and WasDesktop then
      DeleteFile(ExpandConstant('{userdesktop}\QuotaDesk.lnk'));
  end;
end;

procedure RegisterPreviousData(PreviousDataKey: Integer);
begin
  if WantDesktop then SetPreviousData(PreviousDataKey, 'DesktopShortcut', '1')
  else SetPreviousData(PreviousDataKey, 'DesktopShortcut', '0');
end;

procedure DeinitializeSetup();
var I: Integer;
begin
  if not HasBackup then exit;
  if not Success then
    for I := 0 to Previous.Count - 1 do
      if not FileCopy(ExpandConstant('{tmp}\previous-') + IntToStr(I), Previous[I], False) then
        Log('Cannot restore ' + Previous[I]);
  Previous.Free;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var Code: Integer; Parameters: String;
begin
  if CurUninstallStep <> usUninstall then exit;
  Parameters := '--uninstall';
  if UninstallSilent then Parameters := Parameters + ' --keep-data';
  if FileExists(ExpandConstant('{app}\QuotaDesk.exe')) then begin
    if not Exec(ExpandConstant('{app}\QuotaDesk.exe'), Parameters, ExpandConstant('{app}'), SW_SHOWNORMAL, ewWaitUntilTerminated, Code)
       or (Code <> 0) then begin
      Log('Maintenance did not complete.');
      if not UninstallSilent then MsgBox(L('Some data or connections may remain. Check the QuotaDesk folder in Local AppData.',
        '部分資料或連線可能保留。請檢查本機 AppData 的 QuotaDesk 資料夾。'), mbInformation, MB_OK);
    end;
  end;
end;
