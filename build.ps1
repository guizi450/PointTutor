param([ValidateSet('Community','Review','GitHub')][string]$Edition='Community',[switch]$Tests,[string]$Output="PointTutor.exe")
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$fx = "C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8"
$rt = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$sdk = (dotnet --version).Trim()
$cc = "$env:ProgramFiles\dotnet\sdk\$sdk\Roslyn\bincore\csc.dll"
$sdkDir=Join-Path $PSScriptRoot "runtime\sdk"
$libDir=Join-Path $PSScriptRoot "runtime\lib"
& "$PSScriptRoot\scripts\setup\prepare_build.ps1"
if (!(Test-Path "$sdkDir\Windows.Foundation.UniversalApiContract.winmd")) {
    New-Item -Path $sdkDir -ItemType Directory -Force | Out-Null
    $zip = "$PSScriptRoot\runtime\downloads\contracts.zip"
    New-Item -Path (Split-Path $zip) -ItemType Directory -Force | Out-Null
    Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/microsoft.windows.sdk.contracts/10.0.19041.1/microsoft.windows.sdk.contracts.10.0.19041.1.nupkg' -OutFile $zip
    Expand-Archive -LiteralPath $zip -DestinationPath "$sdkDir\contracts" -Force
    Copy-Item "$sdkDir\contracts\ref\netstandard2.0\Windows.Foundation.*Contract.winmd" $sdkDir -Force
}
$libs = @('mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','System.Net.Http','System.Web.Extensions','System.Security','System.IO.Compression','System.Xml','System.Xml.Linq','System.Speech','Microsoft.CSharp','UIAutomationClient','UIAutomationTypes','WindowsBase')
$refs = @($libs | ForEach-Object {"/r:$fx\$_.dll"})
$refs += @('PresentationCore','PresentationFramework','System.Xaml','WindowsFormsIntegration') | ForEach-Object {"/r:$fx\$_.dll"}
$refs += @("/r:$libDir\WpfMath.dll","/r:$libDir\XamlMath.Shared.dll")
$refs += @('System.Runtime','System.Runtime.InteropServices','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks','System.Collections','System.IO') | ForEach-Object {"/r:$fx\Facades\$_.dll"}
$refs += "/r:$rt\System.Runtime.WindowsRuntime.dll"
$refs += '/r:C:\Program Files (x86)\Windows Kits\10\UnionMetadata\Facade\Windows.WinMD'
$refs += @('FoundationContract','UniversalApiContract') | ForEach-Object {"/r:$sdkDir\Windows.Foundation.$_.winmd"}
$files = @(Get-ChildItem "$PSScriptRoot\src\desktop\*.cs" -Recurse | ForEach-Object FullName)
if($Tests){
    $outputPath=Join-Path $PSScriptRoot 'artifacts\tests\Checks.exe'
    $files += "$PSScriptRoot\tests\Checks.cs"
    $options = @('/t:exe',"/out:$outputPath",'/main:PointTutor.Checks')
}else{
    if([IO.Path]::IsPathRooted($Output)){throw 'Use a relative output path within the project.'}
    if($Output -eq 'PointTutor.exe'){$outputPath=Join-Path $PSScriptRoot $Output}
    elseif([IO.Path]::GetFileName($Output) -eq $Output){$outputPath=Join-Path $PSScriptRoot "artifacts\builds\$Output"}
    else{$outputPath=Join-Path $PSScriptRoot $Output}
    $options = @('/t:winexe',"/out:$outputPath",'/main:PointTutor.Program','/win32icon:src\desktop\PointTutor.ico')
}
$outputPath=[IO.Path]::GetFullPath($outputPath)
$project=[IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\')+'\'
if(!$outputPath.StartsWith($project,[StringComparison]::OrdinalIgnoreCase)){throw "Build output must be in project."}
$parent=Split-Path $outputPath
New-Item -Path $parent -ItemType Directory -Force | Out-Null
$probe='runtime\lib'
if($parent -ne $PSScriptRoot){
    $probe='lib'
    $depDir=Join-Path $parent $probe
    New-Item -Path $depDir -ItemType Directory -Force | Out-Null
    Copy-Item -LiteralPath "$libDir\WpfMath.dll","$libDir\XamlMath.Shared.dll" -Destination $depDir -Force
}
$config='<?xml version="1.0" encoding="utf-8"?><configuration><runtime><AppContextSwitchOverrides value="Switch.System.Net.DontEnableSchUseStrongCrypto=false;Switch.System.Net.DontEnableSystemDefaultTlsVersions=false"/><assemblyBinding xmlns="urn:schemas-microsoft-com:asm.v1"><probing privatePath="'+$probe+'"/></assemblyBinding></runtime></configuration>'
[IO.File]::WriteAllText($outputPath+'.config',$config,[Text.UTF8Encoding]::new($false))
if($Edition -ne 'Community'){$options+='/define:GITHUB_BUILD'}
if($Edition -eq 'GitHub'){
    $origin=$env:POINTTUTOR_GITHUB_ORIGIN
    if($origin -cnotmatch '\Ahttps://[a-z0-9.-]+\.app\.tcloudbase\.com/pointtutor\z'){throw 'Set POINTTUTOR_GITHUB_ORIGIN to the public CloudBase HTTPS endpoint.'}
    $generated=Join-Path $PSScriptRoot 'artifacts/GitHubBuild.cs'
    New-Item -ItemType Directory -Path (Split-Path $generated) -Force | Out-Null
    ('namespace PointTutor { internal static class GitHubBuild { internal const string Endpoint="'+$origin+'"; }}') | Set-Content $generated -Encoding utf8
    $files+=$generated
    $options+='/define:GITHUB_LIVE'
}
dotnet $cc /nologo /noconfig /nostdlib+ /langversion:latest /optimize+ /platform:x64 /utf8output /codepage:65001 /resource:src\desktop\PointTutor.ico,PointTutor.ico @refs @options @files
if ($LASTEXITCODE) {throw 'Build failed'}
if (!$Tests -and $Output -eq 'PointTutor.exe') {
    # Explorer may retain the old image when a rebuild reuses the same path.
    if (!('PointTutorShellRefresh' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class PointTutorShellRefresh {
    [DllImport("shell32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
    public static extern void SHChangeNotify(int evt, uint flags, string path, IntPtr other);
}
'@
    }
    [PointTutorShellRefresh]::SHChangeNotify(0x2000,0x1005,$outputPath,[IntPtr]::Zero)
    [PointTutorShellRefresh]::SHChangeNotify(0x1000,0x1005,$project,[IntPtr]::Zero)
}
Write-Output "Built $outputPath"
