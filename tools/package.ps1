# Builds the module in Release and packages the VRCFaceTracking "Install from ZIP" archive:
#   dist\GalaxyXRRootFT-v<Version>.zip  =  GalaxyXRRootFT.dll + module.json  (both at the zip root)
#
# Usage:  powershell -ExecutionPolicy Bypass -File tools\package.ps1 [-Dotnet <path to dotnet.exe>]
param(
    [string]$Dotnet = 'dotnet'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $root 'GalaxyXRRootFT\GalaxyXRRootFT.csproj'
$meta = Get-Content (Join-Path $root 'res\module.json') -Raw | ConvertFrom-Json
$version = $meta.Version

[xml]$csproj = Get-Content $proj
$projVersion = ($csproj.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
if ($projVersion -ne $version) {
    throw "Version mismatch: module.json has $version but GalaxyXRRootFT.csproj has $projVersion"
}

& $Dotnet build $proj -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }

$out = Join-Path $root 'GalaxyXRRootFT\bin\Release\net7.0'
$dll = Join-Path $out $meta.DllFileName
$json = Join-Path $out 'module.json'
foreach ($f in @($dll, $json)) { if (-not (Test-Path $f)) { throw "Missing build output: $f" } }

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$zip = Join-Path $dist "GalaxyXRRootFT-v$version.zip"
if (Test-Path $zip) { Remove-Item $zip }

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    foreach ($f in @($dll, $json)) {
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $f, (Split-Path -Leaf $f))
    }
} finally {
    $archive.Dispose()
}

$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
Write-Host "Packaged $zip"
Write-Host "SHA-256  $hash"
