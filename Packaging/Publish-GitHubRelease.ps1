<#
.SYNOPSIS
    Publishes the latest BullPen Windows & Linux release archives to GitHub Releases
    on SComps/Bullpen, removing all prior releases and old tags so only the most
    current release (V1.0.0-current) is retained.
    Works out of the box using Git's configured credential helper (no gh CLI required).
#>
[CmdletBinding()]
param(
    [string]$Version = "",
    [string]$Repo = "SComps/Bullpen",
    [string]$Tag = "V1.0.0-current"
)

$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $PSScriptRoot
$ReleaseDir  = Join-Path $ProjectRoot "Releases"

if ([string]::IsNullOrWhiteSpace($Version)) {
    $buildNumFile = Join-Path $PSScriptRoot "build_number.txt"
    if (Test-Path $buildNumFile) {
        $num = [int](Get-Content $buildNumFile -Raw).Trim()
        $Version = "1.0.0.{0:D3}" -f $num
    } else {
        throw "Could not determine version; pass -Version explicitly."
    }
}

$winZip = Join-Path $ReleaseDir "BullPen-$Version-windows-x64.zip"
$linTgz = Join-Path $ReleaseDir "BullPen-$Version-linux-x64.tar.gz"
$shaTxt = Join-Path $ReleaseDir "SHA256SUMS.txt"

foreach ($f in @($winZip, $linTgz, $shaTxt)) {
    if (-not (Test-Path $f)) { throw "Missing release artifact: $f" }
}

$relTitle = "BullPen $Tag (Build $Version)"
$relNotes = @"
### BullPen Computer Room — Build $Version

- **Windows x64 Portable**: ``BullPen-$Version-windows-x64.zip``
- **Linux x64 Portable**: ``BullPen-$Version-linux-x64.tar.gz``
- **Checksums**: ``SHA256SUMS.txt``
"@

function Get-GitHubToken {
    if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_TOKEN)) { return $env:GITHUB_TOKEN.Trim() }
    if (-not [string]::IsNullOrWhiteSpace($env:GH_TOKEN)) { return $env:GH_TOKEN.Trim() }

    $tmp = [System.IO.Path]::GetTempFileName()
    try {
        [System.IO.File]::WriteAllText($tmp, "protocol=https`nhost=github.com`n`n", (New-Object System.Text.UTF8Encoding($false)))
        $prevGcm = $env:GCM_INTERACTIVE
        $env:GCM_INTERACTIVE = "never"
        try {
            $out = & cmd.exe /c "git credential fill < `"$tmp`"" 2>$null
        } finally {
            $env:GCM_INTERACTIVE = $prevGcm
        }
        foreach ($line in $out) {
            if ($line -match '^password=(.+)$') {
                return $Matches[1].Trim()
            }
        }
    } finally {
        if (Test-Path $tmp) { Remove-Item $tmp -Force -ErrorAction SilentlyContinue }
    }
    return ""
}

$token = Get-GitHubToken
if ([string]::IsNullOrWhiteSpace($token)) {
    throw "Could not obtain GitHub credentials from environment or 'git credential fill'."
}

$headers = @{
    Authorization          = "Bearer $token"
    Accept                 = "application/vnd.github+json"
    "User-Agent"           = "BullPen-Release-Publisher"
    "X-GitHub-Api-Version" = "2022-11-28"
}

[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

# 1. Remove prior app releases so only the most current release remains (preserve persistent demo-media release)
$existing = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases?per_page=100" -Headers $headers -Method Get
foreach ($rel in $existing) {
    if ($rel.tag_name -eq "demo-media") { continue }
    Write-Host "Deleting prior GitHub release '$($rel.tag_name)' (id=$($rel.id))..." -ForegroundColor Yellow
    Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases/$($rel.id)" -Headers $headers -Method Delete | Out-Null
    try {
        Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/git/refs/tags/$([System.Uri]::EscapeDataString($rel.tag_name))" -Headers $headers -Method Delete | Out-Null
    } catch { }
}

# 2. Tag current HEAD and force-push tag
Push-Location $ProjectRoot
try {
    & git tag -f $Tag
    & git push -f origin $Tag
} finally {
    Pop-Location
}

# 3. Create fresh release and upload latest archives
$body = @{
    tag_name         = $Tag
    target_commitish = "main"
    name             = $relTitle
    body             = $relNotes
    draft            = $false
    prerelease       = $false
    make_latest      = "true"
} | ConvertTo-Json

Write-Host "Creating GitHub release '$Tag' (Build $Version)..." -ForegroundColor Cyan
$created = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases" -Headers $headers -Method Post -Body $body -ContentType "application/json"
$uploadBase = ($created.upload_url -replace '\{\?.*\}$', '')

$uploads = @(
    @{ Path = $winZip; ContentType = "application/zip" },
    @{ Path = $linTgz; ContentType = "application/gzip" },
    @{ Path = $shaTxt; ContentType = "text/plain" }
)

foreach ($u in $uploads) {
    $fname = [System.IO.Path]::GetFileName($u.Path)
    $uri = "${uploadBase}?name=$([System.Uri]::EscapeDataString($fname))"
    Write-Host "Uploading $fname..." -ForegroundColor Cyan
    $res = $null
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        try {
            $res = Invoke-RestMethod -Uri $uri -Headers $headers -Method Post -InFile $u.Path -ContentType $u.ContentType -TimeoutSec 300
            break
        } catch {
            if ($attempt -eq 3) { throw }
            Write-Host "Upload attempt $attempt failed for $fname ($($_.Exception.Message)); retrying in 3s..." -ForegroundColor Yellow
            Start-Sleep -Seconds 3
        }
    }
    Write-Host "[OK] Uploaded $($res.name) ($([math]::Round($res.size / 1MB, 2)) MB)" -ForegroundColor Green
}

Write-Host "[OK] Published $Tag (Build $Version) -> $($created.html_url)" -ForegroundColor Green
