<#
.SYNOPSIS
    Increments the persistent build number in Packaging\build_number.txt, formats it
    as 1.0.0.###, stamps project.godot and BullPen.csproj, and returns the version string.
#>
[CmdletBinding()]
param(
    [string]$BaseVersion = "1.0.0"
)

$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $PSScriptRoot
$CounterFile = Join-Path $PSScriptRoot "build_number.txt"
$ProjFile    = Join-Path $ProjectRoot "project.godot"
$CsprojFile  = Join-Path $ProjectRoot "BullPen.csproj"

$current = 0
if (Test-Path $CounterFile) {
    $raw = ([System.IO.File]::ReadAllText($CounterFile)).Trim()
    [void][int]::TryParse($raw, [ref]$current)
}

$next = $current + 1
$version = "{0}.{1:D3}" -f $BaseVersion, $next

# Persist incremented counter
[System.IO.File]::WriteAllText($CounterFile, "$next`n", [System.Text.UTF8Encoding]::new($false))

# Stamp project.godot config/version
if (Test-Path $ProjFile) {
    $projText = [System.IO.File]::ReadAllText($ProjFile)
    if ($projText -match '(?m)^config/version="[^"]*"') {
        $projText = [System.Text.RegularExpressions.Regex]::Replace(
            $projText, '(?m)^config/version="[^"]*"', "config/version=`"$version`"")
    }
    [System.IO.File]::WriteAllText($ProjFile, $projText, [System.Text.UTF8Encoding]::new($false))
}

# Stamp BullPen.csproj <Version>
if (Test-Path $CsprojFile) {
    $csText = [System.IO.File]::ReadAllText($CsprojFile)
    if ($csText -match '<Version>[^<]*</Version>') {
        $csText = [System.Text.RegularExpressions.Regex]::Replace(
            $csText, '<Version>[^<]*</Version>', "<Version>$version</Version>")
    }
    else {
        $csText = $csText -replace '(</AssemblyName>)', "`$1`r`n    <Version>$version</Version>"
    }
    [System.IO.File]::WriteAllText($CsprojFile, $csText, [System.Text.UTF8Encoding]::new($false))
}

Write-Output $version
