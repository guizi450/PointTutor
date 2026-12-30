param([string]$InnoCompiler,[ValidateSet('Community','Review','GitHub')][string]$Edition='Community')
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Set-Location (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if(!$InnoCompiler){
  $cmd=Get-Command ISCC.exe -ErrorAction SilentlyContinue
  $InnoCompiler=if($cmd){$cmd.Source}else{Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'}
}
if(!(Test-Path -LiteralPath $InnoCompiler -PathType Leaf)){throw 'Install Inno Setup 6.5+ or pass -InnoCompiler <path>.'}
$dir='runtime\installer'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$language=Join-Path $dir 'ChineseSimplified.isl'
$expected='E0B0B350E2245F3C5E65586DFE43D574F6E7F06F2261149ABA284954B3FC9A8D'
if(!(Test-Path -LiteralPath $language)){
  Invoke-WebRequest -Uri 'https://raw.githubusercontent.com/jrsoftware/issrc/6ef32198ef1f7b7b375cd4b6b90896c2a58eb4c2/Files/Languages/ChineseSimplified.isl' -OutFile $language -TimeoutSec 60
}
if((Get-FileHash -LiteralPath $language).Hash -ne $expected){throw 'Chinese translation file hash mismatch.'}
.\build.ps1 -Edition $Edition
$flags=@()
if($Edition -ne 'Community'){$flags+='/DGitHubStats=1'}
if($Edition -eq 'GitHub'){$flags+="/DStatsOrigin=$env:POINTTUTOR_GITHUB_ORIGIN"}
if($Edition -eq 'Review'){$flags+='/DReview=1'}
if($LASTEXITCODE){throw 'Application build failed'}
& $InnoCompiler /Q @flags installer/setup.iss
if($LASTEXITCODE){throw 'English installer build failed'}
& $InnoCompiler /Q @flags /DChineseFirst=1 installer/setup.iss
if($LASTEXITCODE){throw 'Chinese installer build failed'}
Get-ChildItem -LiteralPath 'artifacts/releases' -File -Filter '*.exe' | Select Name,Length
