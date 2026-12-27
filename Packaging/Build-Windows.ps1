<#
.SYNOPSIS
    Builds and packages BullPen Computer Room for Windows x64 using Godot 4.7.2 .NET.

.PARAMETER Version
    Optional version string stamped into the release archive filename.
    Defaults to config/version from project.godot + git commit count (or 0.1.0.local).

.PARAMETER GodotExe
    Optional path to Godot_v4.7.2-stable_mono_win64_console.exe.

.PARAMETER SkipPackage
    Build to Builds\Windows\ only without creating a portable ZIP in Releases\.
#>
[CmdletBinding()]
param(
    [string]$Version = "",
    [string]$GodotExe = "",
    [switch]$SkipPackage
)

$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $PSScriptRoot
$CheckScript = Join-Path $PSScriptRoot "Check-Tools.ps1"

if ([string]::IsNullOrWhiteSpace($GodotExe)) {
    $candidates = @(
        $env:GODOT_BIN,
        "E:\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe",
        "C:\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
    )
    foreach ($c in $candidates) {
        if (-not [string]::IsNullOrWhiteSpace($c) -and (Test-Path $c)) { $GodotExe = $c; break }
    }
}
if ([string]::IsNullOrWhiteSpace($GodotExe) -or -not (Test-Path $GodotExe)) {
    throw "Godot 4.7.2 Mono console executable not found. Pass -GodotExe."
}

& $CheckScript -GodotExe $GodotExe
if ($LASTEXITCODE -ne 0) { throw "Toolchain check failed." }

if ([string]::IsNullOrWhiteSpace($Version)) {
    $NextVerScript = Join-Path $PSScriptRoot "Next-BuildVersion.ps1"
    $Version = (& $NextVerScript | Select-Object -Last 1).Trim()
}

$BuildRoot = Join-Path $ProjectRoot "Builds"
$BuildDir = Join-Path $BuildRoot "Windows"
$ReleaseDir = Join-Path $ProjectRoot "Releases"
$OutExe = Join-Path $BuildDir "BullPen.exe"

New-Item -ItemType Directory -Force -Path $BuildRoot | Out-Null
New-Item -ItemType Directory -Force -Path $BuildDir | Out-Null
New-Item -ItemType Directory -Force -Path $ReleaseDir | Out-Null
# Clean previous build artifacts while PRESERVING UserData (user profiles, room layouts, card decks, paper tapes)
Get-ChildItem -Path $BuildDir -Force | Where-Object { $_.Name -ne "UserData" } | Remove-Item -Recurse -Force
if (-not (Test-Path (Join-Path $BuildRoot ".gdignore"))) { [System.IO.File]::WriteAllText((Join-Path $BuildRoot ".gdignore"), "") }
if (-not (Test-Path (Join-Path $ReleaseDir ".gdignore"))) { [System.IO.File]::WriteAllText((Join-Path $ReleaseDir ".gdignore"), "") }

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " BullPen Computer Room — Windows x64 Build & Package" -ForegroundColor Cyan
Write-Host " Version: $Version" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

Write-Host "[1/4] Building C# project (Release)..." -ForegroundColor Yellow
& dotnet build (Join-Path $ProjectRoot "BullPen.csproj") -c Release
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed." }

Write-Host "[2/4] Importing Godot assets..." -ForegroundColor Yellow
& $GodotExe --headless --path $ProjectRoot --import
if ($LASTEXITCODE -ne 0) { throw "Godot --import failed." }

Write-Host "[3/4] Exporting Windows Desktop release..." -ForegroundColor Yellow
& $GodotExe --headless --path $ProjectRoot --export-release "Windows Desktop" $OutExe
if ($LASTEXITCODE -ne 0) { throw "Godot Windows export failed." }

if (-not (Test-Path $OutExe)) { throw "Expected executable not found: $OutExe" }
$pckFile = Join-Path $BuildDir "BullPen.pck"
if (-not (Test-Path $pckFile)) { throw "Expected pack file not found: $pckFile" }
$dataDirs = Get-ChildItem -Path $BuildDir -Directory -Filter "data_*"
if ($dataDirs.Count -eq 0) { throw "Expected Godot .NET data_* directory not found in $BuildDir (ensure BullPen.sln exists)." }

# Create portable Audio folder with any bundled MP3s so users can easily swap or add tracks
$audioOutDir = Join-Path $BuildDir "Audio"
New-Item -ItemType Directory -Force -Path $audioOutDir | Out-Null
$audioSrcDir = Join-Path $ProjectRoot "Audio"
if (Test-Path $audioSrcDir) {
    Get-ChildItem -Path $audioSrcDir -Filter "*.mp3" -File | Copy-Item -Destination $audioOutDir -Force
}
$audioReadme = @"
BullPen Room Intro Audio
========================
Place any .mp3 file in this Audio folder to have it play once when entering the room.
Press F8 (or click Play/Stop Audio in the top HUD bar) to stop or replay anytime.
Toggle "Auto start audio" under Graphics & Audio (F10).
"@
[System.IO.File]::WriteAllText((Join-Path $audioOutDir "README.txt"), $audioReadme, [System.Text.UTF8Encoding]::new($false))

# Create portable Documents folder for IBM Reference Manuals Bookshelf
$docsOutDir = Join-Path $BuildDir "Documents"
New-Item -ItemType Directory -Force -Path $docsOutDir | Out-Null
$docsSrcDir = Join-Path $ProjectRoot "Documents"
if (Test-Path $docsSrcDir) {
    Get-ChildItem -Path $docsSrcDir -Force | Copy-Item -Destination $docsOutDir -Recurse -Force
}
$packagedDocsDir = Join-Path $PSScriptRoot "Docs"
if (Test-Path $packagedDocsDir) {
    Get-ChildItem -Path $packagedDocsDir -File | Copy-Item -Destination $docsOutDir -Force
}
$docsReadme = @"
BullPen Reference Manuals Library
=================================
Place any .pdf, .txt, .md, .jcl, or .html reference manuals in this Documents folder
(subfolders are supported too).

Click or press E on any IBM Reference Manuals Bookshelf in the 3D room to browse,
preview text manuals inline, or launch PDFs in your default viewer.
"@
if (-not (Test-Path (Join-Path $docsOutDir "README.txt"))) {
    [System.IO.File]::WriteAllText((Join-Path $docsOutDir "README.txt"), $docsReadme, [System.Text.UTF8Encoding]::new($false))
}

# Bundle bullpen_icon.ico alongside BullPen.exe for desktop shortcuts
$icoSrc = Join-Path $ProjectRoot "Assets\Textures\bullpen_icon.ico"
if (Test-Path $icoSrc) {
    Copy-Item -Path $icoSrc -Destination (Join-Path $BuildDir "bullpen_icon.ico") -Force
}

# Bundle OpenGL 3 compatibility fallback launcher for older Intel/integrated GPUs
$compatBat = @"
@echo off
cd /d "%~dp0"
start "" "%~dp0BullPen.exe" --rendering-driver opengl3 %*
"@
[System.IO.File]::WriteAllText((Join-Path $BuildDir "Run-BullPen-OpenGL.bat"), $compatBat, [System.Text.UTF8Encoding]::new($false))

# Write launch README inside build folder
$readmeTxt = @"
BullPen Computer Room (v$Version) — Windows x64
================================================
Run BullPen.exe to launch the 3D Computer Room Designer (Direct3D 12 default).
If your GPU has older graphics drivers, run Run-BullPen-OpenGL.bat to launch
using the OpenGL 3 Compatibility renderer instead.

Controls:
  Click 3D view : Look around (Esc releases mouse cursor)
  WASD + Shift  : Walk / Sprint
  E / Click     : Open Terminal or Printer session while aiming at it
  Tab           : Toggle Walk / Free-Fly Inspection Camera
  M             : Open Room & Placement Designer (Tab 1)
  F8            : Play / Stop Room Intro Audio (from Audio\ folder)
  F9            : Open TCP/IP Connections Manager (Tab 2)
  F10           : Open Display, Graphics & Audio Settings (Tab 3)
  F12           : Exit BullPen
"@
[System.IO.File]::WriteAllText((Join-Path $BuildDir "README.txt"), $readmeTxt, [System.Text.UTF8Encoding]::new($false))

if (-not $SkipPackage) {
    Write-Host "[4/4] Packaging portable Windows ZIP..." -ForegroundColor Yellow
    $zipPath = Join-Path $ReleaseDir "BullPen-$Version-windows-x64.zip"
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    for ($attempt = 1; $attempt -le 5; $attempt++) {
        try {
            Start-Sleep -Seconds 2
            $packageItems = Get-ChildItem -Path $BuildDir -Force | Where-Object { $_.Name -ne "UserData" } | Select-Object -ExpandProperty FullName
            Compress-Archive -Path $packageItems -DestinationPath $zipPath -CompressionLevel Optimal
            break
        } catch {
            if ($attempt -eq 5) { throw }
            Write-Host "Waiting for file lock release before zipping (attempt $attempt/5)..." -ForegroundColor Yellow
        }
    }
    $zipMb = [Math]::Round((Get-Item $zipPath).Length / 1MB, 2)
    Write-Host "[OK] Created: $zipPath ($zipMb MB)" -ForegroundColor Green
} else {
    Write-Host "[4/4] Skipping ZIP packaging (-SkipPackage)." -ForegroundColor Gray
}
