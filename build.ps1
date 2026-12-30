$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$workspace = Split-Path -Parent $root
$wrapper = Join-Path $workspace "IV-SDK.NET.v1.9.1\IVSDKDotNetWrapper.dll"
$csc = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"

if (-not (Test-Path $wrapper)) {
    throw "IVSDKDotNetWrapper.dll not found at: $wrapper"
}
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at: $csc"
}

$distDir = Join-Path $root "dist\IVSDKDotNet\scripts"
$assetsDir = Join-Path $distDir "LibertyCityCustomsPlus\assets"
New-Item -ItemType Directory -Force -Path $assetsDir | Out-Null

$outDll = Join-Path $distDir "LibertyCityCustomsPlus.ivsdk.dll"
$sources = Get-ChildItem -Path (Join-Path $root "src") -Filter "*.cs" | ForEach-Object { $_.FullName }

Write-Host "Compiling $($sources.Count) C# files -> $outDll"
$argsList = @(
    "/target:library",
    "/platform:x86",
    "/optimize+",
    "/nologo",
    "/out:$outDll",
    "/reference:$wrapper",
    "/reference:System.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Windows.Forms.dll",
    "/reference:System.Numerics.dll"
) + $sources

& $csc $argsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Copy-Item -Force (Join-Path $root "LibertyCityCustomsPlus.ini") (Join-Path $distDir "LibertyCityCustomsPlus.ini")

$wavSrc = Join-Path $workspace "Actual Customs By MYHVN 1410 1.1 2026-09-14T18-56Z UWAC0I5p\Install\scripts\LibertyCityCustoms\assets\nitro.wav"
if (Test-Path $wavSrc) {
    Copy-Item -Force $wavSrc (Join-Path $assetsDir "nitro.wav")
    Write-Host "Copied nitro.wav asset."
}

Write-Host "Build succeeded!"
Get-ChildItem -Recurse (Join-Path $root "dist") | Select-Object FullName, Length | Format-Table -AutoSize
