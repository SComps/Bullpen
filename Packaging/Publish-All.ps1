<#
.SYNOPSIS
    Verifies tools, runs headless self-test, builds and publishes both Windows x64
    and Linux x64 release packages for BullPen Computer Room, and writes SHA256SUMS.txt.
#>
[CmdletBinding()]
param(
    [string]$Version = "",
    [string]$GodotExe = "",
    [switch]$SkipSelfTest,
    [switch]$PublishGitHubRelease
)

$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $PSScriptRoot
$CheckScript = Join-Path $PSScriptRoot "Check-Tools.ps1"
$WinScript   = Join-Path $PSScriptRoot "Build-Windows.ps1"
$LinScript   = Join-Path $PSScriptRoot "Build-Linux.ps1"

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

& $CheckScript -GodotExe $GodotExe
if ($LASTEXITCODE -ne 0) { throw "Prerequisite check failed." }

if (-not $SkipSelfTest) {
    Write-Host "Building Debug C# assembly & running BullPen headless runtime self-test..." -ForegroundColor Yellow
    & dotnet build (Join-Path $ProjectRoot "BullPen.csproj") -c Debug
    if ($LASTEXITCODE -ne 0) { throw "Debug dotnet build failed." }
    & $GodotExe --headless --path $ProjectRoot --quit-after 30000 -- --self-test
    if ($LASTEXITCODE -ne 0) { throw "Headless --self-test failed." }
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    $NextVerScript = Join-Path $PSScriptRoot "Next-BuildVersion.ps1"
    $Version = (& $NextVerScript | Select-Object -Last 1).Trim()
}

& $WinScript -Version $Version -GodotExe $GodotExe
if ($LASTEXITCODE -ne 0) { throw "Windows build failed." }

& $LinScript -Version $Version -GodotExe $GodotExe
if ($LASTEXITCODE -ne 0) { throw "Linux build failed." }

$ReleaseDir = Join-Path $ProjectRoot "Releases"
$SumFile = Join-Path $ReleaseDir "SHA256SUMS.txt"

$archives = Get-ChildItem -Path $ReleaseDir -File | Where-Object {
    $_.Extension -in @(".zip", ".gz")
} | Sort-Object Name

$lines = [System.Collections.Generic.List[string]]::new()
foreach ($a in $archives) {
    $h = (Get-FileHash -Path $a.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $lines.Add("$h  $($a.Name)")
}
[System.IO.File]::WriteAllText($SumFile, ($lines -join "`n") + "`n", [System.Text.UTF8Encoding]::new($false))

Write-Host ""
Write-Host "============================================================" -ForegroundColor Green
Write-Host " BullPen Publish Complete (v$Version)" -ForegroundColor Green
Write-Host "============================================================" -ForegroundColor Green
Get-ChildItem -Path $ReleaseDir -File | Select-Object Name, @{N="SizeMB";E={[Math]::Round($_.Length/1MB, 2)}} | Format-Table -AutoSize
Write-Host "Checksums written to: $SumFile" -ForegroundColor Cyan

if ($PublishGitHubRelease) {
    $GhScript = Join-Path $PSScriptRoot "Publish-GitHubRelease.ps1"
    & $GhScript -Version $Version
    if ($LASTEXITCODE -ne 0) { throw "GitHub release upload failed." }
}
