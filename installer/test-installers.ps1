param([switch]$Review)
$ErrorActionPreference='Stop'
Set-Location (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$root=$pwd.Path
if(Test-Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\PointTutor.OpenSource_is1'){throw 'Existing PointTutor Open Source installation: use a clean test account.'}
foreach($case in @(@{Build='en';Lang='en';Extra=''},@{Build='zh';Lang='zh';Extra=''},@{Build='en';Lang='zh';Extra='/LANG=zh'},@{Build='zh';Lang='en';Extra='/LANG=en'})){
  $lang=$case.Lang; $build=$case.Build
  $name="PointTutor_OpenSource_1.3.7_Windows_x64_$($build.ToUpperInvariant()).exe"
  if($Review){$name='Review_'+$name}
  $installer=(Resolve-Path -LiteralPath (Join-Path 'artifacts\releases' $name)).Path
  $target=Join-Path $root ("artifacts\installer-test-"+$lang+'-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
  if(Test-Path -LiteralPath $target){throw 'Test path already exists.'}
  $p=Start-Process -FilePath $installer -WindowStyle Hidden -ArgumentList "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOICONS $($case.Extra) /DIR=""$target""" -Wait -PassThru
  if($p.ExitCode){throw "Install failed: $($p.ExitCode)"}
  try{
    if((Get-Content -LiteralPath "$target\language.default" -Raw).Trim() -ne $lang){throw "Incorrect installer default language: $lang"}
    if(Get-ChildItem -LiteralPath $target -Recurse -File | Where-Object {$_.Extension -in '.gguf','.onnx','.safetensors','.pt','.pth','.ckpt' -or $_.Name -match 'Telemetry|analytics|settings\.json'}){throw 'Unexpected bundled model or private file'}
    $app=Start-Process -FilePath "$target\PointTutor.exe" -WindowStyle Hidden -ArgumentList "--verify-install=$lang" -Wait -PassThru
    if($app.ExitCode){throw "Application smoke test failed: $lang"}
    Write-Output "PASS $lang selected language, settings, model folders, edition and preferences"
  }finally{
    $p=Start-Process -FilePath "$target\unins000.exe" -WindowStyle Hidden -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -Wait -PassThru
    if($p.ExitCode -or (Test-Path -LiteralPath $target)){throw "Uninstall residue: $target"}
    Write-Output "PASS $lang uninstall"
  }
}
