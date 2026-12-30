#define AppVersion "1.3.7"
#ifdef ChineseFirst
  #define LangSuffix "ZH"
#else
  #define LangSuffix "EN"
#endif
[Setup]
AppId=PointTutor.OpenSource
AppName={cm:AppTitle}
AppVersion={#AppVersion}
AppPublisher=guizi450
AppPublisherURL=https://github.com/guizi450/PointTutor
DefaultDirName={localappdata}\Programs\PointTutor-OpenSource
DefaultGroupName={cm:AppTitle}
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
SetupIconFile=..\src\desktop\PointTutor.ico
UninstallDisplayIcon={app}\PointTutor.exe
OutputDir=..\artifacts\releases
#ifdef Review
OutputBaseFilename=Review_PointTutor_OpenSource_{#AppVersion}_Windows_x64_{#LangSuffix}
#else
OutputBaseFilename=PointTutor_OpenSource_{#AppVersion}_Windows_x64_{#LangSuffix}
#endif
WizardStyle=modern
DisableWelcomePage=no
DisableDirPage=no
DisableProgramGroupPage=yes
ShowLanguageDialog=yes
LanguageDetectionMethod=none
UsePreviousLanguage=no
Compression=lzma2/max
SolidCompression=yes
CloseApplications=no
AppMutex=Local\PointTutor.OpenSource.Desktop
[Languages]
#ifdef ChineseFirst
Name: "zh"; MessagesFile: "..\runtime\installer\ChineseSimplified.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"
#else
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "zh"; MessagesFile: "..\runtime\installer\ChineseSimplified.isl"
#endif
[LangOptions]
zh.DialogFontName=Microsoft YaHei UI
zh.DialogFontSize=9
[Messages]
zh.WelcomeLabel1=欢迎安装指尖课堂（开源版）
zh.FinishedHeadingLabel=指尖课堂（开源版）已安装
en.WelcomeLabel1=Welcome to PointTutor
en.FinishedHeadingLabel=PointTutor is installed
[CustomMessages]
zh.ReviewDir=安装位置
en.ReviewDir=Installation folder
zh.ReviewModels=本地模型
en.ReviewModels=Local models
zh.ReviewHelp=安装后可查看下载链接和存放位置。仅使用 API 和系统语音可跳过。
en.ReviewHelp=See downloads and folders after setup. API mode with Windows speech needs no models.
zh.ReviewDesktop=将在桌面创建快捷方式
en.ReviewDesktop=Create a desktop shortcut
zh.ReviewNoDesktop=不创建桌面快捷方式
en.ReviewNoDesktop=No desktop shortcut
zh.ReviewShortcuts=快捷方式
en.ReviewShortcuts=Shortcuts
en.StatsOpt=Share anonymous usage statistics to improve PointTutor (optional)
zh.StatsOpt=分享匿名使用统计，帮助优化讲解速度和稳定性（可选）
en.AppTitle=PointTutor Open Source
zh.AppTitle=指尖课堂（开源版）
en.CreateDesktop=Create a desktop shortcut
zh.CreateDesktop=创建桌面快捷方式
en.OpenApp=Launch PointTutor
zh.OpenApp=启动指尖课堂
en.Models=Optional Model Setup
zh.Models=可选模型安装
en.OpenModelGuide=Model download guide
zh.OpenModelGuide=模型下载指引
en.ModelFinish=Click Finish to open the model download guide.
zh.ModelFinish=点击「完成」打开模型下载指引。
en.DotNetRequired=.NET Framework 4.8 is required. Please install it first.
zh.DotNetRequired=需要 .NET Framework 4.8，请先安装。
en.Lightweight=This installer does not include AI model weights. Use a model API with system speech, or launch Optional Model Setup after installation.
zh.Lightweight=安装包不包含 AI 模型权重。可直接使用自填 API 与系统语音，也可在安装后运行「可选模型安装」。
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktop}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
[Files]
Source: "..\PointTutor.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\PointTutor.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\runtime\lib\WpfMath.dll"; DestDir: "{app}\runtime\lib"; Flags: ignoreversion
Source: "..\runtime\lib\XamlMath.Shared.dll"; DestDir: "{app}\runtime\lib"; Flags: ignoreversion
Source: "..\src\workers\*.py"; DestDir: "{app}\src\workers"; Flags: ignoreversion
Source: "..\scripts\setup\setup_local.py"; DestDir: "{app}\scripts\setup"; Flags: ignoreversion
Source: "..\scripts\setup\setup_voice.py"; DestDir: "{app}\scripts\setup"; Flags: ignoreversion
Source: "..\scripts\setup\model_setup.ps1"; DestDir: "{app}\scripts\setup"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}\notices"; Flags: ignoreversion
Source: "..\docs\licenses\*.txt"; DestDir: "{app}\notices"; Flags: ignoreversion
Source: "..\docs\licenses\*.md"; DestDir: "{app}\notices"; Flags: ignoreversion
[Dirs]
Name: "{app}\runtime\models\vision"
Name: "{app}\runtime\models\asr"
Name: "{app}\runtime\models\qwen-tts"
Name: "{app}\runtime\llama"
[Icons]
Name: "{group}\{cm:AppTitle}"; Filename: "{app}\PointTutor.exe"; WorkingDir: "{app}"
Name: "{group}\{cm:Models}"; Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\scripts\setup\model_setup.ps1"""; WorkingDir: "{app}"
Name: "{group}\{cm:UninstallProgram,{cm:AppTitle}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{cm:AppTitle}"; Filename: "{app}\PointTutor.exe"; WorkingDir: "{app}"; Tasks: desktopicon
Name: "{group}\{cm:OpenModelGuide}"; Filename: "{app}\PointTutor.exe"; Parameters: "--model-guide"; WorkingDir: "{app}"
[UninstallDelete]
Type: files; Name: "{app}\language.default"
[Code]
#ifdef GitHubStats
var
  StatsBox: TNewCheckBox;
  StatsDir: String;
  SeenChoice: Boolean;
#endif
function InitializeSetup(): Boolean;
var R: Cardinal;
begin
  Result := (RegQueryDWordValue(HKLM32, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', R) and (R >= 528040));
  if not Result then MsgBox(CustomMessage('DotNetRequired'), mbError, MB_OK);
end;
procedure InitializeWizard();
begin
#ifdef GitHubStats
  StatsDir := ExpandConstant('{localappdata}\PointTutor.OpenSource\github-stats\');
  SeenChoice := False;
  StatsBox := TNewCheckBox.Create(WizardForm);
  StatsBox.Parent := WizardForm.ReadyPage;
  StatsBox.Caption := CustomMessage('StatsOpt');
  StatsBox.SetBounds(0, WizardForm.ReadyPage.ClientHeight-ScaleY(33), WizardForm.ReadyPage.ClientWidth, ScaleY(24));
  StatsBox.Visible := not WizardSilent and not FileExists(StatsDir+'state.dat');
  StatsBox.Checked := StatsBox.Visible and not FileExists(StatsDir+'install.choice');
#endif
  WizardForm.WelcomeLabel2.Caption := CustomMessage('Lightweight') + #13#10#13#10 + WizardForm.WelcomeLabel2.Caption;
end;
procedure CurPageChanged(CurPageID: Integer);
begin
#ifdef GitHubStats
  if (CurPageID = wpReady) and StatsBox.Visible then begin
    SeenChoice := not WizardSilent;
    WizardForm.ReadyLabel.AutoSize := False;
    WizardForm.ReadyLabel.WordWrap := True;
    WizardForm.ReadyLabel.Height := StatsBox.Top - ScaleY(10);
    WizardForm.ReadyLabel.Caption := CustomMessage('ReviewDir') + #13#10 + WizardDirValue + #13#10#13#10 +
       CustomMessage('ReviewModels') + #13#10 + CustomMessage('ReviewHelp') + #13#10#13#10 +
       CustomMessage('ReviewShortcuts') + #13#10;
    if WizardIsTaskSelected('desktopicon') then
      WizardForm.ReadyLabel.Caption := WizardForm.ReadyLabel.Caption + CustomMessage('ReviewDesktop')
    else
      WizardForm.ReadyLabel.Caption := WizardForm.ReadyLabel.Caption + CustomMessage('ReviewNoDesktop');
    WizardForm.ReadyMemo.Visible := Length(WizardDirValue) > 110;
    if WizardForm.ReadyMemo.Visible then begin
      WizardForm.ReadyLabel.Caption := CustomMessage('ReviewDir');
      WizardForm.ReadyLabel.Height := ScaleY(22);
      WizardForm.ReadyMemo.Height := StatsBox.Top - WizardForm.ReadyMemo.Top - ScaleY(10);
    end;
  end;
#endif
  if CurPageID = wpFinished then begin
    WizardForm.FinishedLabel.Caption := CustomMessage('ModelFinish');
    WizardForm.FinishedLabel.AutoSize := False;
    WizardForm.FinishedLabel.AdjustHeight;
  end;
end;
procedure CurStepChanged(CurStep: TSetupStep);
var Code: Integer;
#ifdef StatsOrigin
  Choice: String;
#endif
begin
  if (CurStep = ssDone) and not WizardSilent then begin
    if not ExecAsOriginalUser(ExpandConstant('{app}\PointTutor.exe'), '--model-guide=' + ActiveLanguage,
        ExpandConstant('{app}'), SW_SHOWNORMAL, ewNoWait, Code) then
      MsgBox(SysErrorMessage(Code), mbError, MB_OK);
  end;
  if CurStep = ssPostInstall then begin
    if not SaveStringToFile(ExpandConstant('{app}\language.default'), ActiveLanguage + #13#10, False) then
      RaiseException('Unable to save the installer language.');
#ifdef StatsOrigin
    if SeenChoice and not WizardSilent and not FileExists(StatsDir+'state.dat') then begin
      if ForceDirectories(StatsDir) then begin
        Choice := 'no';
        if StatsBox.Checked then Choice := 'yes|{#StatsOrigin}';
        if not SaveStringToFile(StatsDir+'install.choice',Choice,False) then
          Log('Could not save optional analytics preference.');
      end;
    end;
#endif
  end;
end;
