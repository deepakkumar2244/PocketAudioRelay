param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist'))
$ErrorActionPreference = 'Stop'
$out = New-Item -Path $OutputDirectory -ItemType Directory -Force
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) { throw '.NET Framework C# compiler not found.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Get-NuGetAssembly([string]$Id,[string]$Version,[string]$Entry,[string]$Name) {
    $zip = Join-Path $out.FullName "$Id-$Version.zip"
    $dll = Join-Path $out.FullName $Name
    Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/$Id/$Version/$Id.$Version.nupkg" -OutFile $zip
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        $file = $archive.GetEntry($Entry)
        if ($null -eq $file) { throw "Expected dependency missing: $Id/$Entry" }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($file, $dll, $true)
    } finally {
        $archive.Dispose()
    }
    return $dll
}
$dll = Get-NuGetAssembly 'naudio' '1.10.0' 'lib/net35/NAudio.dll' 'NAudio.dll'
$qr = Get-NuGetAssembly 'qrcoder' '1.4.3' 'lib/net40/QRCoder.dll' 'QRCoder.dll'
$logo = Join-Path (Split-Path $PSScriptRoot -Parent) 'docs\duod-studio.png'
$exe = Join-Path $out.FullName 'PocketAudioRelay.exe'
& $csc /nologo /optimize+ /target:winexe /main:Bootstrap /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "/reference:$dll" "/resource:$dll,NAudio.dll" "/reference:$qr" "/resource:$qr,QRCoder.dll" "/resource:$logo,DUODStudio.png" "/out:$exe" (Join-Path $PSScriptRoot 'PocketAudioRelay.cs')
if ($LASTEXITCODE -ne 0) { throw "Compilation failed: $LASTEXITCODE" }
Copy-Item (Join-Path $PSScriptRoot 'NAudio-LICENSE.txt'),(Join-Path $PSScriptRoot 'QRCoder-LICENSE.txt') $out.FullName -Force
Write-Output $exe
