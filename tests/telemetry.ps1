$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
$cc="$env:ProgramFiles\dotnet\sdk\$(dotnet --version)\Roslyn\bincore\csc.dll"
$fx='C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8'
$refs='mscorlib','System','System.Core','System.Security','System.Net.Http','System.Web.Extensions','System.Windows.Forms','System.Drawing' |ForEach-Object {"/r:$fx\$_.dll"}
New-Item -ItemType Directory -Force artifacts/analytics|Out-Null
dotnet $cc /nologo /noconfig /nostdlib+ /langversion:latest /utf8output @refs /out:artifacts/analytics/ClientTests.exe src/desktop/Telemetry.cs tests/TelemetryTests.cs
if($LASTEXITCODE){throw 'build'}
./artifacts/analytics/ClientTests.exe
if($LASTEXITCODE){throw 'client tests'}
