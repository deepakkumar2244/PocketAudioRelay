$ErrorActionPreference = 'Stop'
$out = New-Item -Path (Join-Path $PSScriptRoot 'dist') -ItemType Directory -Force
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) { throw '.NET Framework C# compiler not found.' }
$dll = Join-Path $out.FullName 'NAudio.dll'
$zip = Join-Path $out.FullName 'NAudio-1.10.0.zip'
Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/naudio/1.10.0/naudio.1.10.0.nupkg' -OutFile $zip
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $entry = $archive.GetEntry('lib/net35/NAudio.dll')
    if ($null -eq $entry) { throw 'Expected NAudio assembly missing.' }
    [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $dll, $true)
} finally {
    $archive.Dispose()
}
$logo = Join-Path (Split-Path $PSScriptRoot -Parent) 'docs\duod-studio.png'
$exe = Join-Path $out.FullName 'PocketAudioRelay.exe'
& $csc /nologo /optimize+ /target:winexe /main:Bootstrap /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "/reference:$dll" "/resource:$dll,NAudio.dll" "/resource:$logo,DUODStudio.png" "/out:$exe" (Join-Path $PSScriptRoot 'PocketAudioRelay.cs')
if ($LASTEXITCODE -ne 0) { throw "Compilation failed: $LASTEXITCODE" }
Copy-Item (Join-Path $PSScriptRoot 'NAudio-LICENSE.txt') $out.FullName -Force
Write-Output $exe
