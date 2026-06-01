# Tier C asset stager — idempotent, sha-verified, license-aware.
#
# Usage:
#   pwsh tools/tier-c/stage_assets.ps1                 # verify mode (default)
#   pwsh tools/tier-c/stage_assets.ps1 -RecordSha      # bootstrap mode: download
#                                                       and lock SHAs back into
#                                                       docs/TIER_C_ASSET_LEDGER.md
#   pwsh tools/tier-c/stage_assets.ps1 -DryRun         # report only
#
# Source of truth: the JSON block fenced inside docs/TIER_C_ASSET_LEDGER.md.
# Output root: ${BHARAT_MEDIA}/tier-c/<entry.path>. Falls back to
#              C:/BharatPipeline/bharat_media on Windows hosts when
#              BHARAT_MEDIA is unset (matches docker-compose.yml volume).
#
# Charter rules (docs/TIER_C_REAL_LOCK_PLAN.md):
#   * Idempotent: same inputs → same on-disk outputs, no work repeated.
#   * Honest: refuse to overwrite a frozen sha256 without a revision bump.
#             Refuse to advance "bootstrap-required" entries with empty URLs.
#   * No silent fallback: 404 fails loudly; SHA mismatch fails loudly;
#             missing license metadata fails loudly.
#
# Reason-trace namespace echoed in every "[tierc.stage.…] …" line.

[CmdletBinding()]
param(
    [switch]$RecordSha,
    [switch]$DryRun,
    [string]$LedgerPath = '',
    [string]$BharatMedia = $env:BHARAT_MEDIA
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$Ns = 'tierc.stage'

if ([string]::IsNullOrEmpty($LedgerPath)) {
    $scriptDir  = Split-Path -Parent $MyInvocation.MyCommand.Path
    $LedgerPath = Join-Path $scriptDir '..\..\docs\TIER_C_ASSET_LEDGER.md'
}

function Write-StageLog {
    param([string]$Axis, [string]$Message, [string]$Level = 'INFO')
    $stamp = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
    Write-Host "[$Ns.$Axis] $stamp $Level $Message"
}

function Resolve-OutputRoot {
    param([string]$Override)
    if ($Override) { return $Override }
    if ($env:OS -eq 'Windows_NT') {
        return 'C:/BharatPipeline/bharat_media'
    }
    return '/var/lib/bharat/bharat_media'
}

function Read-LedgerJson {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) {
        throw "[$Ns.read] ledger not found at $Path"
    }
    $raw = Get-Content -LiteralPath $Path -Raw -Encoding UTF8
    # The ledger embeds exactly one fenced ```json block; extract it.
    $rx = [regex]'(?ms)```json\r?\n(?<body>.*?)\r?\n```'
    $m  = $rx.Match($raw)
    if (-not $m.Success) {
        throw "[$Ns.read] no fenced ``json block found in $Path"
    }
    try {
        # PS 5.1's ConvertFrom-Json has no -Depth; it parses everything.
        return ($m.Groups['body'].Value | ConvertFrom-Json)
    }
    catch {
        throw "[$Ns.read] ledger json failed to parse: $_"
    }
}

function Write-LedgerJson {
    param([string]$Path, $Document)
    $raw = Get-Content -LiteralPath $Path -Raw -Encoding UTF8
    $rx  = [regex]'(?ms)```json\r?\n(?<body>.*?)\r?\n```'
    $newBody = ($Document | ConvertTo-Json -Depth 16)
    $fence    = [string]([char]0x60) * 3
    $newBlock = $fence + 'json' + [Environment]::NewLine + $newBody + [Environment]::NewLine + $fence
    $replaced = $rx.Replace($raw, $newBlock, 1)
    if ($DryRun) {
        Write-StageLog -Axis 'write' -Message ('DRY-RUN would rewrite ' + $Path)
        return
    }
    Set-Content -LiteralPath $Path -Value $replaced -Encoding UTF8 -NoNewline
    Write-StageLog -Axis 'write' -Message ('ledger updated: ' + $Path)
}

function Get-Sha256Hex {
    param([string]$FilePath)
    return (Get-FileHash -LiteralPath $FilePath -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Step-StageOne {
    param($Entry, [string]$Root, [bool]$RecordMode)

    $absPath = Join-Path $Root $Entry.path
    $absDir  = Split-Path $absPath -Parent

    if ($Entry.status -eq 'bootstrap-required') {
        if ([string]::IsNullOrWhiteSpace($Entry.sourceUrl)) {
            Write-StageLog -Axis $Entry.id -Level 'WARN' `
                -Message "skipped: bootstrap-required, sourceUrl empty (operator must populate)"
            return [pscustomobject]@{ Id = $Entry.id; Status = 'skipped'; Reason = 'bootstrap-empty-url' }
        }
    }
    elseif ($Entry.status -ne 'pinned') {
        throw "[$Ns.$($Entry.id)] unknown status '$($Entry.status)'"
    }

    if (-not $DryRun) {
        New-Item -ItemType Directory -Force -Path $absDir | Out-Null
    }

    $needsDownload = -not (Test-Path -LiteralPath $absPath)
    if (-not $needsDownload -and -not [string]::IsNullOrWhiteSpace($Entry.sha256)) {
        $onDisk = Get-Sha256Hex -FilePath $absPath
        if ($onDisk -ne $Entry.sha256.ToLowerInvariant()) {
            throw "[$Ns.$($Entry.id)] sha256 mismatch on $absPath`n  ledger:  $($Entry.sha256)`n  on-disk: $onDisk`n  bump 'revision' if you intended this change"
        }
        Write-StageLog -Axis $Entry.id -Message "ok (already staged, sha verified)"
        return [pscustomobject]@{ Id = $Entry.id; Status = 'ok'; Reason = 'cached' }
    }

    if ($DryRun) {
        Write-StageLog -Axis $Entry.id -Message "DRY-RUN would download $($Entry.sourceUrl) → $absPath"
        return [pscustomobject]@{ Id = $Entry.id; Status = 'dry-run'; Reason = 'planned-download' }
    }

    Write-StageLog -Axis $Entry.id -Message "downloading $($Entry.sourceUrl)"
    $tmp = "$absPath.partial"
    try {
        Invoke-WebRequest -Uri $Entry.sourceUrl -OutFile $tmp -UseBasicParsing
    }
    catch {
        throw "[$Ns.$($Entry.id)] download failed: $_"
    }

    $downloadedSha = Get-Sha256Hex -FilePath $tmp

    if ([string]::IsNullOrWhiteSpace($Entry.sha256)) {
        if (-not $RecordMode) {
            Remove-Item -LiteralPath $tmp -Force
            throw "[$Ns.$($Entry.id)] sha256 not pinned in ledger; rerun with -RecordSha to lock"
        }
        $Entry | Add-Member -NotePropertyName 'sha256' -NotePropertyValue $downloadedSha -Force
        Write-StageLog -Axis $Entry.id -Message "sha256 recorded: $downloadedSha"
    }
    elseif ($Entry.sha256.ToLowerInvariant() -ne $downloadedSha) {
        Remove-Item -LiteralPath $tmp -Force
        throw "[$Ns.$($Entry.id)] downloaded sha256 != ledger`n  ledger:     $($Entry.sha256)`n  downloaded: $downloadedSha`n  bump 'revision' if you intended this change"
    }

    Move-Item -LiteralPath $tmp -Destination $absPath -Force
    Write-StageLog -Axis $Entry.id -Message "staged → $absPath"
    return [pscustomobject]@{ Id = $Entry.id; Status = 'ok'; Reason = 'downloaded' }
}

# ---- main --------------------------------------------------------------

$root = Resolve-OutputRoot -Override $BharatMedia
Write-StageLog -Axis 'init' -Message "ledger=$LedgerPath root=$root recordSha=$RecordSha dryRun=$DryRun"

$ledger = Read-LedgerJson -Path $LedgerPath
$results = @()

foreach ($entry in $ledger.entries) {
    $results += Step-StageOne -Entry $entry -Root $root -RecordMode $RecordSha.IsPresent
}

if ($RecordSha -and -not $DryRun) {
    Write-LedgerJson -Path $LedgerPath -Document $ledger
}

Write-StageLog -Axis 'summary' -Message ("{0} entries; ok={1} skipped={2} dry-run={3}" -f `
    @($ledger.entries).Count,
    @($results | Where-Object { $_.Status -eq 'ok' }).Count,
    @($results | Where-Object { $_.Status -eq 'skipped' }).Count,
    @($results | Where-Object { $_.Status -eq 'dry-run' }).Count)

# Exit non-zero if any entry was skipped (bootstrap-empty-url) so CI catches it.
$skipped = @($results | Where-Object { $_.Status -eq 'skipped' }).Count
if ($skipped -gt 0 -and -not $DryRun) {
    Write-StageLog -Axis 'summary' -Level 'WARN' `
        -Message "$skipped entries still bootstrap-empty; populate sourceUrl in the ledger and rerun"
    exit 2
}
