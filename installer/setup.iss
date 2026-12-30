#define AppVersion "1.3.5"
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
OutputBaseFilename=PointTutor_OpenSource_{#AppVersion}_Windows_x64_{#LangSuffix}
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
[CustomMessages]
en.AppTitle=PointTutor Open Source
zh.AppTitle=指尖课堂（开源版）
en.CreateDesktop=Create a desktop shortcut
zh.CreateDesktop=创建桌面快捷方式
en.OpenApp=Launch PointTutor
zh.OpenApp=启动指尖课堂
en.Models=Optional Model Setup
zh.Models=可选模型安装
en.OpenModelGuide=Open model download guide (optional)
zh.OpenModelGuide=打开模型下载指引（可选）
en.ModelFinish=PointTutor is installed. No AI models are bundled.%n%nChoose what you need:%n• Microphone recognition: SenseVoiceSmall (optional)%n• Natural voice: Qwen3-TTS 1.7B CustomVoice (optional)%n• Local screen understanding: Qwen3-VL 4B (optional)%n%nFor basic use, enter your own API key and use Windows speech. No local models required. Select the guide below to see download links and setup steps.
zh.ModelFinish=指尖课堂已安装，安装包未内置 AI 模型。%n%n按需下载：%n• 麦克风语音识别：SenseVoiceSmall（可选）%n• 自然朗读：Qwen3-TTS 1.7B CustomVoice（可选）%n• 本地看屏：Qwen3-VL 4B（可选）%n%n基础使用只需填写 API Key，使用 Windows 系统语音，无需本地模型。勾选下方指引即可查看下载链接和安装方式。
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
[UninstallDelete]
Type: files; Name: "{app}\language.default"
[Run]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\scripts\setup\model_setup.ps1"" -Language {language}"; WorkingDir: "{app}"; Description: "{cm:OpenModelGuide}"; Flags: nowait postinstall skipifsilent unchecked
Filename: "{app}\PointTutor.exe"; WorkingDir: "{app}"; Description: "{cm:OpenApp}"; Flags: nowait postinstall skipifsilent
[Code]
function InitializeSetup(): Boolean;
var R: Cardinal;
begin
  Result := (RegQueryDWordValue(HKLM32, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', R) and (R >= 528040));
  if not Result then MsgBox(CustomMessage('DotNetRequired'), mbError, MB_OK);
end;
procedure InitializeWizard();
begin
  WizardForm.WelcomeLabel2.Caption := CustomMessage('Lightweight') + #13#10#13#10 + WizardForm.WelcomeLabel2.Caption;
end;
procedure CurPageChanged(CurPageID: Integer);
var Delta: Integer;
begin
  if CurPageID = wpFinished then begin
    WizardForm.FinishedLabel.Caption := CustomMessage('ModelFinish');
    Delta := WizardForm.FinishedLabel.Height;
    WizardForm.FinishedLabel.AutoSize := False;
    WizardForm.FinishedLabel.AdjustHeight;
    Delta := WizardForm.FinishedLabel.Height - Delta;
    if Delta > 0 then begin
      WizardForm.RunList.Top := WizardForm.RunList.Top + Delta;
      WizardForm.RunList.Height := WizardForm.RunList.Height - Delta;
    end;
  end;
end;
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then begin
    if not SaveStringToFile(ExpandConstant('{app}\language.default'), ActiveLanguage + #13#10, False) then
      RaiseException('Unable to save the installer language.');
  end;
end;
