<#
.SYNOPSIS
    Verifies that all required tools for BullPen (Godot 4.7.2 .NET, .NET SDK,
    GodotSharp NuGet packages, Windows/Linux export templates, and packaging tools)
    are installed and ready.

.PARAMETER GodotExe
    Optional path to Godot_v4.7.2-stable_mono_win64_console.exe.

.PARAMETER WarnOnly
    Report missing items as warnings instead of exiting with a non-zero exit code.
#>
[CmdletBinding()]
param(
    [string]$GodotExe = "",
    [switch]$WarnOnly
)

$ErrorActionPreference = "Stop"

function Resolve-GodotConsoleExe {
    param([string]$ExplicitPath)
    if (-not [string]::IsNullOrWhiteSpace($ExplicitPath) -and (Test-Path $ExplicitPath)) {
        return (Resolve-Path $ExplicitPath).Path
    }
    $candidates = @(
        $env:GODOT_BIN,
        "E:\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe",
        "E:\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe",
        "C:\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
    )
    foreach ($c in $candidates) {
        if (-not [string]::IsNullOrWhiteSpace($c) -and (Test-Path $c)) {
            return (Resolve-Path $c).Path
        }
    }
    $cmd = Get-Command "godot" -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    return $null
}

$failures = [System.Collections.Generic.List[string]]::new()

Write-Host "=== BullPen Toolchain Verification ===" -ForegroundColor Cyan

# 1. Godot 4.7.2 Mono (.NET)
$resolvedGodot = Resolve-GodotConsoleExe -ExplicitPath $GodotExe
if ($resolvedGodot) {
    $godotVer = ((& $resolvedGodot --version 2>$null) | Out-String).Trim()
    if ($LASTEXITCODE -eq 0 -and $godotVer -match "4\.7\.2.*mono") {
        Write-Host "[OK] Godot .NET: $resolvedGodot ($godotVer)" -ForegroundColor Green
    } else {
        Write-Host "[WARN] Godot found at $resolvedGodot but version is '$godotVer' (expected 4.7.2.*.mono)" -ForegroundColor Yellow
        $failures.Add("Godot 4.7.2 Mono version mismatch: $godotVer")
    }
} else {
    Write-Host "[MISSING] Godot 4.7.2 Mono console executable not found." -ForegroundColor Red
    $failures.Add("Godot 4.7.2 Mono executable")
}

# 2. .NET SDK
$dotnetCmd = Get-Command "dotnet" -ErrorAction SilentlyContinue
if ($dotnetCmd) {
    $dotnetVer = (& dotnet --version 2>$null)
    $sdks = (& dotnet --list-sdks 2>$null)
    $hasNet8OrHigher = $false
    foreach ($s in $sdks) {
        if ($s -match "^(8|9|10|11)\.") { $hasNet8OrHigher = $true; break }
    }
    if ($hasNet8OrHigher) {
        Write-Host "[OK] .NET SDK: $dotnetVer ($($dotnetCmd.Source))" -ForegroundColor Green
    } else {
        Write-Host "[MISSING] .NET 8.0+ SDK required. Found: $dotnetVer" -ForegroundColor Red
        $failures.Add(".NET 8.0+ SDK")
    }
} else {
    Write-Host "[MISSING] dotnet CLI not found in PATH." -ForegroundColor Red
    $failures.Add("dotnet CLI")
}

# 3. GodotSharp local NuGet packages
if ($resolvedGodot) {
    $godotDir = Split-Path -Parent $resolvedGodot
    $nupkgDir = Join-Path $godotDir "GodotSharp\Tools\nupkgs"
    $sdkPkg = Join-Path $nupkgDir "Godot.NET.Sdk.4.7.2.nupkg"
    if (Test-Path $sdkPkg) {
        Write-Host "[OK] GodotSharp NuGet packages: $nupkgDir" -ForegroundColor Green
    } else {
        Write-Host "[WARN] Local Godot.NET.Sdk.4.7.2.nupkg not found in $nupkgDir" -ForegroundColor Yellow
    }
}

# 4. Godot 4.7.2.stable.mono Export Templates (Windows + Linux)
$templateDir = Join-Path $env:APPDATA "Godot\export_templates\4.7.2.stable.mono"
$winTemplate = Join-Path $templateDir "windows_release_x86_64.exe"
$linTemplate = Join-Path $templateDir "linux_release.x86_64"

if (Test-Path $winTemplate) {
    $lenMb = [Math]::Round((Get-Item $winTemplate).Length / 1MB, 1)
    Write-Host "[OK] Windows Export Template: $winTemplate ($lenMb MB)" -ForegroundColor Green
} else {
    Write-Host "[MISSING] Windows Export Template not found: $winTemplate" -ForegroundColor Red
    $failures.Add("Windows export template (run Install-GodotExportTemplates.ps1)")
}

if (Test-Path $linTemplate) {
    $lenMb = [Math]::Round((Get-Item $linTemplate).Length / 1MB, 1)
    Write-Host "[OK] Linux Export Template: $linTemplate ($lenMb MB)" -ForegroundColor Green
} else {
    Write-Host "[MISSING] Linux Export Template not found: $linTemplate" -ForegroundColor Red
    $failures.Add("Linux export template (run Install-GodotExportTemplates.ps1)")
}

# 5. Packaging tools (tar.exe for Linux .tar.gz)
$tarCmd = Get-Command "tar.exe" -ErrorAction SilentlyContinue
if ($tarCmd) {
    Write-Host "[OK] tar.exe: $($tarCmd.Source)" -ForegroundColor Green
} else {
    Write-Host "[MISSING] tar.exe not found (needed for Linux .tar.gz packaging)." -ForegroundColor Red
    $failures.Add("tar.exe")
}

if ($failures.Count -gt 0) {
    Write-Host ""
    Write-Host "Missing/failing prerequisites:" -ForegroundColor Red
    foreach ($f in $failures) { Write-Host "  - $f" -ForegroundColor Red }
    if (-not $WarnOnly) { exit 1 }
} else {
    Write-Host ""
    Write-Host "All required tools and export templates are verified and ready." -ForegroundColor Green
}
