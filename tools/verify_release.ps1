param([string]$CandidateDirectory)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
Set-Location -LiteralPath $root
$repo = 'minele-AFk/huixing-artist-assistant'
$latest = Get-Content -LiteralPath 'release\latest.json' -Raw | ConvertFrom-Json
$version = ([xml](Get-Content -LiteralPath 'src\Assistant\Assistant.csproj' -Raw)).Project.PropertyGroup.Version
if ($latest.repository -ne $repo -or $latest.version -ne $version -or $latest.tag -ne "v$version") {
    throw 'Release metadata does not match this project and version'
}
if ($latest.asset -notmatch '^huixing-artist-assistant-[0-9.]+-win-x64\.zip$' -or $latest.sha256 -notmatch '^[a-f0-9]{64}$') {
    throw 'Invalid release asset metadata'
}
if (!$CandidateDirectory) { $CandidateDirectory = Join-Path $root "artifacts\publish-$version" }
$CandidateDirectory = [IO.Path]::GetFullPath($CandidateDirectory)
if (!$CandidateDirectory.StartsWith($root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Download verification must stay inside this project'
}
$python = if ($env:HUIXING_PYTHON) { $env:HUIXING_PYTHON } else { (Get-Command python -ErrorAction Stop).Source }
$env:PYTHONIOENCODING = 'utf-8'
function Run([string]$program, [string[]]$arguments) {
    & $program @arguments
    if ($LASTEXITCODE -ne 0) { throw "$program failed ($LASTEXITCODE)" }
}
$raw = & gh release view $latest.tag --repo $repo --json tagName,isDraft,url,assets,targetCommitish
if ($LASTEXITCODE -ne 0) { throw 'Cannot read published release' }
$published = $raw | ConvertFrom-Json
if ($published.isDraft -or $published.tagName -ne $latest.tag) { throw 'Release is not published' }
$assets = @($published.assets | Where-Object name -eq $latest.asset)
$checksums = @($published.assets | Where-Object name -eq 'SHA256SUMS.txt')
if ($assets.Count -ne 1 -or $checksums.Count -ne 1) { throw 'Expected release assets missing or ambiguous' }
$asset = $assets[0]
if ($asset.state -ne 'uploaded' -or $asset.digest -ne ('sha256:' + $latest.sha256)) {
    throw 'GitHub asset digest or upload state mismatch'
}
$download = Join-Path $CandidateDirectory 'download-check'
New-Item -ItemType Directory -Path $download -Force | Out-Null
foreach ($name in @($asset.name, 'SHA256SUMS.txt')) {
    # Use the actual GitHub name; GitHub normalizes non-ASCII upload names.
    $path = Join-Path $download $name
    $expected = if ($name -eq $asset.name) { $asset } else { $checksums[0] }
    if (Test-Path -LiteralPath $path) {
        $digest = 'sha256:' + (Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant()
        if ($digest -ne $expected.digest -or (Get-Item -LiteralPath $path).Length -ne $expected.size) {
            throw "Existing download differs: $name; preserve it and inspect before retrying"
        }
    } else {
        Run 'gh' @('release', 'download', $latest.tag, '--repo', $repo, '--pattern', $name, '--dir', $download)
    }
}
$downloaded = Join-Path $download $asset.name
if ((Get-FileHash -LiteralPath $downloaded).Hash.ToLowerInvariant() -ne $latest.sha256 -or (Get-Item -LiteralPath $downloaded).Length -ne $asset.size) {
    throw 'Published download hash or size mismatch; local cleanup not performed'
}
$sum = (Get-Content -LiteralPath (Join-Path $download 'SHA256SUMS.txt') -Raw).Trim()
if ($sum -ne ($latest.sha256 + '  ' + $asset.name)) { throw 'Published checksum filename or hash mismatch' }
Run $python @('-B', 'tools/verify_bundle.py', $downloaded)
$report = [ordered]@{
    version = $version
    tag = $latest.tag
    release = $published.url
    target_commit = $published.targetCommitish
    asset = $asset.name
    bytes = $asset.size
    sha256 = $latest.sha256
    download_verified = $true
    checksum_verified = $true
    game_live_verified = $false
}
$report | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $root "artifacts\github-download-$version.json") -Encoding utf8
Write-Output ("Verified published download: " + $published.url)
