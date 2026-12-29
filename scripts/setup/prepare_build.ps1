$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$root=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$lib=Join-Path $root 'runtime/lib'
New-Item -ItemType Directory -Force -Path $lib | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
foreach($name in @('WpfMath','XamlMath.Shared')){
    $dest=Join-Path $lib "$name.dll"
    if(Test-Path -LiteralPath $dest){continue}
    $id=$name.ToLowerInvariant()
    $zip=Join-Path ([IO.Path]::GetTempPath()) ("pointtutor-"+[Guid]::NewGuid().ToString('N')+".nupkg")
    try{
        Invoke-WebRequest -Uri "https://api.nuget.org/v3-flatcontainer/$id/2.1.0/$id.2.1.0.nupkg" -OutFile $zip -TimeoutSec 90
        $z=[IO.Compression.ZipFile]::OpenRead($zip)
        try{
            $entry=$z.GetEntry("lib/net462/$name.dll")
            if(!$entry){throw "Missing .NET Framework assembly: $name"}
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$dest,$false)
        }finally{$z.Dispose()}
    }finally{if(Test-Path -LiteralPath $zip){Remove-Item -LiteralPath $zip}}
}
Write-Output 'Build dependencies ready.'
