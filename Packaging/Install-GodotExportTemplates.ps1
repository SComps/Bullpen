<#
.SYNOPSIS
    Downloads and installs the official Godot 4.7.2-stable Mono (.NET) export templates
    into %APPDATA%\Godot\export_templates\4.7.2.stable.mono\ so Windows and Linux exports work.
#>
[CmdletBinding()]
param(
    [switch]$Force
)

$ErrorActionPreference = "Stop"

$VersionTag = "4.7.2-stable"
$TemplateFolderName = "4.7.2.stable.mono"
$Url = "https://github.com/godotengine/godot/releases/download/$VersionTag/Godot_v4.7.2-stable_mono_export_templates.tpz"

$TemplatesRoot = Join-Path $env:APPDATA "Godot\export_templates"
$TargetDir = Join-Path $TemplatesRoot $TemplateFolderName
$WinTpl = Join-Path $TargetDir "windows_release_x86_64.exe"
$LinTpl = Join-Path $TargetDir "linux_release.x86_64"

if (-not $Force -and (Test-Path $WinTpl) -and (Test-Path $LinTpl)) {
    Write-Host "[OK] Godot $TemplateFolderName export templates already installed at: $TargetDir" -ForegroundColor Green
    exit 0
}

$curl = (Get-Command "curl.exe" -ErrorAction Stop).Source
$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) ("godot_tpl_" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
$tpzPath = Join-Path $tempDir "Godot_v4.7.2-stable_mono_export_templates.tpz"
$extractDir = Join-Path $tempDir "extracted"

New-Item -ItemType Directory -Force -Path $tempDir | Out-Null
New-Item -ItemType Directory -Force -Path $extractDir | Out-Null

try {
    Write-Host "Downloading Godot $TemplateFolderName export templates (~1.15 GB)..." -ForegroundColor Yellow
    Write-Host "Source: $Url"
    & $curl -L --fail --retry 3 --retry-delay 3 --progress-bar -o $tpzPath $Url
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $tpzPath)) {
        throw "Failed to download export templates from $Url"
    }

    Write-Host "Extracting export templates archive..." -ForegroundColor Yellow
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($tpzPath, $extractDir)

    $extractedTemplates = Join-Path $extractDir "templates"
    if (-not (Test-Path $extractedTemplates)) {
        $extractedTemplates = $extractDir
    }

    New-Item -ItemType Directory -Force -Path $TemplatesRoot | Out-Null
    if (Test-Path $TargetDir) {
        Remove-Item -Path $TargetDir -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $TargetDir | Out-Null

    Write-Host "Installing templates to $TargetDir..." -ForegroundColor Yellow
    Get-ChildItem -Path $extractedTemplates -Force | Move-Item -Destination $TargetDir -Force

    if (-not (Test-Path $WinTpl)) {
        throw "Windows release template missing after extraction: $WinTpl"
    }
    if (-not (Test-Path $LinTpl)) {
        throw "Linux release template missing after extraction: $LinTpl"
    }

    Write-Host "[OK] Installed Godot $TemplateFolderName export templates successfully." -ForegroundColor Green
    Get-ChildItem $TargetDir | Select-Object Name, Length | Format-Table -AutoSize
}
finally {
    if (Test-Path $tempDir) {
        Remove-Item -Path $tempDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
