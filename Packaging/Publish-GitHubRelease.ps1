<#
.SYNOPSIS
    Publishes the latest BullPen Windows & Linux release archives to GitHub Releases
    on SComps/Bullpen, removing all prior releases and old tags so only the most
    current release (V1.0.0-current) is retained.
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
$relNotes = "Current BullPen Computer Room build ($Version) — Windows x64 portable (.zip), Linux x64 portable (.tar.gz), and SHA-256 checksums."

$ghCmd = Get-Command gh -ErrorAction SilentlyContinue
if ($ghCmd) {
    Write-Host "Using GitHub CLI ($($ghCmd.Source)) to replace prior releases on $Repo..." -ForegroundColor Cyan

    # Remove ALL prior GitHub releases (and their tags) so only the most current release remains
    $existingTags = & gh release list --repo $Repo --limit 100 --json tagName -q '.[].tagName'
    foreach ($oldTag in $existingTags) {
        if (-not [string]::IsNullOrWhiteSpace($oldTag)) {
            Write-Host "Removing prior GitHub release '$oldTag'..." -ForegroundColor Yellow
            & gh release delete $oldTag --repo $Repo --yes --cleanup-tag
        }
    }

    # Point tag to current HEAD and push
    Push-Location $ProjectRoot
    try {
        & git tag -f $Tag
        & git push -f origin $Tag
    } finally {
        Pop-Location
    }

    Write-Host "Creating GitHub release '$Tag' (Build $Version) and uploading archives..." -ForegroundColor Green
    & gh release create $Tag $winZip $linTgz $shaTxt `
        --repo $Repo `
        --title $relTitle `
        --notes $relNotes `
        --latest
    if ($LASTEXITCODE -ne 0) { throw "gh release create failed." }

    Write-Host "[OK] Published $Tag (Build $Version) to https://github.com/$Repo/releases/tag/$Tag" -ForegroundColor Green
    exit 0
}

$token = $env:GITHUB_TOKEN
if ([string]::IsNullOrWhiteSpace($token)) { $token = $env:GH_TOKEN }
if ([string]::IsNullOrWhiteSpace($token)) {
    throw "Neither GitHub CLI ('gh') nor GITHUB_TOKEN/GH_TOKEN environment variable is available. Install GitHub CLI ('winget install GitHub.cli' then 'gh auth login') or set GITHUB_TOKEN."
}

$headers = @{
    Authorization          = "Bearer $token"
    Accept                 = "application/vnd.github+json"
    "User-Agent"           = "BullPen-Release-Publisher"
    "X-GitHub-Api-Version" = "2022-11-28"
}

# 1. Remove ALL prior GitHub releases and their remote tags
$existing = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases?per_page=100" -Headers $headers -Method Get
foreach ($rel in $existing) {
    Write-Host "Deleting prior GitHub release '$($rel.tag_name)' (id=$($rel.id))..." -ForegroundColor Yellow
    Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases/$($rel.id)" -Headers $headers -Method Delete | Out-Null
    try {
        Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/git/refs/tags/$([System.Uri]::EscapeDataString($rel.tag_name))" -Headers $headers -Method Delete | Out-Null
    } catch { }
}

# 2. Push fresh tag to HEAD
Push-Location $ProjectRoot
try {
    & git tag -f $Tag
    & git push -f origin $Tag
} finally {
    Pop-Location
}

# 3. Create new release and upload latest archives
$body = @{
    tag_name         = $Tag
    target_commitish = "main"
    name             = $relTitle
    body             = $relNotes
    draft            = $false
    prerelease       = $false
    make_latest      = "true"
} | ConvertTo-Json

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
    $res = Invoke-RestMethod -Uri $uri -Headers $headers -Method Post -InFile $u.Path -ContentType $u.ContentType
    Write-Host "[OK] Uploaded $($res.name) ($([math]::Round($res.size / 1MB, 2)) MB)" -ForegroundColor Green
}

Write-Host "[OK] Published $Tag (Build $Version) to $($created.html_url)" -ForegroundColor Green
