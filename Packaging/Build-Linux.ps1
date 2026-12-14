<#
.SYNOPSIS
    Builds and packages BullPen Computer Room for Linux x64 using Godot 4.7.2 .NET,
    producing a portable .tar.gz archive with LF-only launcher and desktop install scripts.

.PARAMETER Version
    Optional version string stamped into the release archive filename.

.PARAMETER GodotExe
    Optional path to Godot_v4.7.2-stable_mono_win64_console.exe.

.PARAMETER SkipPackage
    Build to Builds\Linux\ only without creating a .tar.gz archive in Releases\.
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
$BuildDir = Join-Path $BuildRoot "Linux"
$ReleaseDir = Join-Path $ProjectRoot "Releases"
$OutBin = Join-Path $BuildDir "BullPen.x86_64"

New-Item -ItemType Directory -Force -Path $BuildRoot | Out-Null
New-Item -ItemType Directory -Force -Path $BuildDir | Out-Null
New-Item -ItemType Directory -Force -Path $ReleaseDir | Out-Null
# Clean previous build artifacts while PRESERVING UserData (user profiles, room layouts, card decks, paper tapes)
Get-ChildItem -Path $BuildDir -Force | Where-Object { $_.Name -ne "UserData" } | Remove-Item -Recurse -Force
if (-not (Test-Path (Join-Path $BuildRoot ".gdignore"))) { [System.IO.File]::WriteAllText((Join-Path $BuildRoot ".gdignore"), "") }
if (-not (Test-Path (Join-Path $ReleaseDir ".gdignore"))) { [System.IO.File]::WriteAllText((Join-Path $ReleaseDir ".gdignore"), "") }

function Write-LfFile {
    param([string]$Path, [string]$Text)
    $lf = $Text -replace "`r`n", "`n"
    [System.IO.File]::WriteAllText($Path, $lf, [System.Text.UTF8Encoding]::new($false))
}

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " BullPen Computer Room — Linux x64 Build & Package" -ForegroundColor Cyan
Write-Host " Version: $Version" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

Write-Host "[1/4] Building C# project (Release)..." -ForegroundColor Yellow
& dotnet build (Join-Path $ProjectRoot "BullPen.csproj") -c Release
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed." }

Write-Host "[2/4] Importing Godot assets..." -ForegroundColor Yellow
& $GodotExe --headless --path $ProjectRoot --import
if ($LASTEXITCODE -ne 0) { throw "Godot --import failed." }

Write-Host "[3/4] Exporting Linux x86_64 release..." -ForegroundColor Yellow
& $GodotExe --headless --path $ProjectRoot --export-release "Linux" $OutBin
if ($LASTEXITCODE -ne 0) { throw "Godot Linux export failed." }

if (-not (Test-Path $OutBin)) { throw "Expected Linux binary not found: $OutBin" }
$pckFile = Join-Path $BuildDir "BullPen.pck"
if (-not (Test-Path $pckFile)) { throw "Expected pack file not found: $pckFile" }
$dataDirs = Get-ChildItem -Path $BuildDir -Directory -Filter "data_*"
if ($dataDirs.Count -eq 0) { throw "Expected Godot .NET data_* directory not found in $BuildDir (ensure BullPen.sln exists)." }

# Bundle application icon for .desktop shortcut
$iconSrc = Join-Path $ProjectRoot "Assets\Textures\bullpen_icon.png"
if (Test-Path $iconSrc) {
    Copy-Item -Path $iconSrc -Destination (Join-Path $BuildDir "bullpen_icon.png") -Force
}

# Create LF-only Linux launcher and desktop install scripts
$runSh = @'
#!/usr/bin/env bash
set -euo pipefail
SOURCE="${BASH_SOURCE[0]}"
while [ -L "$SOURCE" ]; do
    DIR="$(cd -P "$(dirname "$SOURCE")" && pwd)"
    SOURCE="$(readlink "$SOURCE")"
    [[ "$SOURCE" != /* ]] && SOURCE="$DIR/$SOURCE"
done
SCRIPT_DIR="$(cd -P "$(dirname "$SOURCE")" && pwd)"
chmod +x "$SCRIPT_DIR/BullPen.x86_64" 2>/dev/null || true
cd "$SCRIPT_DIR"
exec "$SCRIPT_DIR/BullPen.x86_64" "$@"
'@
Write-LfFile -Path (Join-Path $BuildDir "run-bullpen.sh") -Text $runSh

$installSh = @'
#!/usr/bin/env bash
set -euo pipefail
SOURCE="${BASH_SOURCE[0]}"
while [ -L "$SOURCE" ]; do
    DIR="$(cd -P "$(dirname "$SOURCE")" && pwd)"
    SOURCE="$(readlink "$SOURCE")"
    [[ "$SOURCE" != /* ]] && SOURCE="$DIR/$SOURCE"
done
SCRIPT_DIR="$(cd -P "$(dirname "$SOURCE")" && pwd)"

INSTALL_DIR="${HOME}/.local/share/bullpen-computer-room"
BIN_DIR="${HOME}/.local/bin"
APP_DIR="${HOME}/.local/share/applications"
DESKTOP_DIR="${HOME}/Desktop"
DESKTOP_FILE="$APP_DIR/bullpen-computer-room.desktop"

mkdir -p "$INSTALL_DIR" "$BIN_DIR" "$APP_DIR"
cp -a "$SCRIPT_DIR"/. "$INSTALL_DIR"/
chmod +x "$INSTALL_DIR/BullPen.x86_64" "$INSTALL_DIR/run-bullpen.sh" "$INSTALL_DIR/install.sh" "$INSTALL_DIR/uninstall.sh"

ln -sf "$INSTALL_DIR/run-bullpen.sh" "$BIN_DIR/bullpen"

cat > "$DESKTOP_FILE" <<EOF
[Desktop Entry]
Version=1.0
Type=Application
Name=BullPen Computer Room
Comment=User-definable IBM Mainframe Computer Room Designer
Exec="$INSTALL_DIR/run-bullpen.sh"
Path=$INSTALL_DIR
Icon=$INSTALL_DIR/bullpen_icon.png
Terminal=false
Categories=Utility;Graphics;
StartupWMClass=BullPen
EOF
chmod +x "$DESKTOP_FILE"

if [ -d "$DESKTOP_DIR" ]; then
    DESKTOP_SHORTCUT="$DESKTOP_DIR/BullPen Computer Room.desktop"
    cp -f "$DESKTOP_FILE" "$DESKTOP_SHORTCUT"
    chmod +x "$DESKTOP_SHORTCUT"
    if command -v gio >/dev/null 2>&1; then
        gio set "$DESKTOP_SHORTCUT" metadata::trusted true 2>/dev/null || true
    fi
fi

if command -v update-desktop-database >/dev/null 2>&1; then
    update-desktop-database "$APP_DIR" 2>/dev/null || true
fi

echo "Installed BullPen Computer Room to: $INSTALL_DIR"
echo "  - Terminal command: $BIN_DIR/bullpen"
echo "  - App menu entry:   $DESKTOP_FILE"
if [ -d "$DESKTOP_DIR" ]; then
    echo "  - Desktop shortcut: $DESKTOP_DIR/BullPen Computer Room.desktop"
fi
'@
Write-LfFile -Path (Join-Path $BuildDir "install.sh") -Text $installSh

$uninstallSh = @'
#!/usr/bin/env bash
set -euo pipefail
rm -rf "${HOME}/.local/share/bullpen-computer-room"
rm -f "${HOME}/.local/bin/bullpen"
rm -f "${HOME}/.local/share/applications/bullpen-computer-room.desktop"
rm -f "${HOME}/Desktop/BullPen Computer Room.desktop"
rm -f "${HOME}/Desktop/bullpen-computer-room.desktop"
if command -v update-desktop-database >/dev/null 2>&1; then
    update-desktop-database "${HOME}/.local/share/applications" 2>/dev/null || true
fi
echo "Uninstalled BullPen Computer Room."
'@
Write-LfFile -Path (Join-Path $BuildDir "uninstall.sh") -Text $uninstallSh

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
Write-LfFile -Path (Join-Path $audioOutDir "README.txt") -Text $audioReadme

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
    Write-LfFile -Path (Join-Path $docsOutDir "README.txt") -Text $docsReadme
}

$readmeTxt = @"
BullPen Computer Room (v$Version) — Linux x64
=============================================
Quick start (portable):
  ./run-bullpen.sh

Optional user desktop install (adds app menu entry, ~/Desktop shortcut, and 'bullpen' command):
  ./install.sh
"@
Write-LfFile -Path (Join-Path $BuildDir "README.txt") -Text $readmeTxt

if (-not $SkipPackage) {
    Write-Host "[4/4] Packaging Linux .tar.gz archive (with POSIX +x permissions)..." -ForegroundColor Yellow
    $stageRoot = Join-Path $ReleaseDir "_stage_linux"
    $stageInner = Join-Path $stageRoot "BullPen-$Version-linux-x64"
    if (Test-Path $stageRoot) { Remove-Item $stageRoot -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $stageInner | Out-Null

    Get-ChildItem -Path $BuildDir -Force | Where-Object { $_.Name -ne "UserData" } | Copy-Item -Destination $stageInner -Recurse -Force

    $tgzPath = Join-Path $ReleaseDir "BullPen-$Version-linux-x64.tar.gz"
    if (Test-Path $tgzPath) { Remove-Item $tgzPath -Force }

    $pythonCmd = Get-Command python -ErrorAction SilentlyContinue
    if ($pythonCmd) {
        $pyPack = @'
import os, sys, tarfile

stage_root, folder_name, out_tgz = sys.argv[1], sys.argv[2], sys.argv[3]
src_dir = os.path.join(stage_root, folder_name)

def set_posix_perms(tarinfo):
    tarinfo.uid = 0
    tarinfo.gid = 0
    tarinfo.uname = ""
    tarinfo.gname = ""
    if tarinfo.isdir():
        tarinfo.mode = 0o755
    else:
        base = os.path.basename(tarinfo.name)
        if base.endswith(".sh") or base.endswith(".x86_64") or base.endswith(".desktop"):
            tarinfo.mode = 0o755
        else:
            tarinfo.mode = 0o644
    return tarinfo

with tarfile.open(out_tgz, "w:gz") as tf:
    tf.add(src_dir, arcname=folder_name, filter=set_posix_perms)
'@
        $pyFile = Join-Path $stageRoot "_pack_linux.py"
        Write-LfFile -Path $pyFile -Text $pyPack
        try {
            & $pythonCmd.Source $pyFile $stageRoot "BullPen-$Version-linux-x64" $tgzPath
            if ($LASTEXITCODE -ne 0) { throw "Python tar.gz packaging failed." }
        }
        finally {
            Remove-Item $stageRoot -Recurse -Force -ErrorAction SilentlyContinue
        }
    } else {
        Push-Location $stageRoot
        try {
            & tar.exe -czf $tgzPath "BullPen-$Version-linux-x64"
            if ($LASTEXITCODE -ne 0) { throw "tar.exe packaging failed." }
        }
        finally {
            Pop-Location
            Remove-Item $stageRoot -Recurse -Force -ErrorAction SilentlyContinue
        }
    }

    $tgzMb = [Math]::Round((Get-Item $tgzPath).Length / 1MB, 2)
    Write-Host "[OK] Created: $tgzPath ($tgzMb MB)" -ForegroundColor Green
} else {
    Write-Host "[4/4] Skipping .tar.gz packaging (-SkipPackage)." -ForegroundColor Gray
}
