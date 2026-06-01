# AL2 — Asset library FS scanner (PowerShell wrapper).
#
# Walks ${env:BHARAT_ASSETS} (default C:\BharatPipeline\assets), parses each
# file via the AL1 path contract, computes SHA-256, and emits a deterministic
# ledger to {root}\_registry\ledger.json.
#
# This wrapper invokes the C# scanner (FsLedgerScanner) via dotnet run on a
# tiny launcher stamped at AL2 (or, until that launcher exists, instructs the
# operator to run the C# gate suite which exercises the same code path).
#
# Reason-trace Ns="asset.fs.scanner.ps".  Charter rule #2: no -Force / -Confirm bypass.

[CmdletBinding()]
param(
    [string]$Root = $(if ($env:BHARAT_ASSETS) { $env:BHARAT_ASSETS } else { 'C:\BharatPipeline\assets' }),
    [switch]$WhatIf
)

$ErrorActionPreference = 'Stop'
$Ns = 'asset.fs.scanner.ps'

if (-not (Test-Path -LiteralPath $Root -PathType Container)) {
    Write-Error "[$Ns] root not found: $Root"
    exit 1
}

Write-Host "[$Ns] scan root: $Root" -ForegroundColor Cyan
Write-Host "[$Ns] this PS1 is a thin wrapper. The authoritative scanner lives in:"
Write-Host "       SharedLibrary.Intelligence.Assets.V2.Scanning.FsLedgerScanner"
Write-Host "       Run: dotnet test tests/IntegrationTests --filter 'FullyQualifiedName~AssetLibraryV2Scanning' "
Write-Host "       to exercise the same code path under the determinism gate."

if ($WhatIf) {
    Write-Host "[$Ns] -WhatIf supplied; no files written."
    exit 0
}

# Until the dotnet CLI launcher lands at AL3+, this script enumerates the tree
# read-only so the operator can confirm coverage before running the real scan.
$count = 0
Get-ChildItem -LiteralPath $Root -Recurse -File -ErrorAction Stop | ForEach-Object {
    $rel = $_.FullName.Substring($Root.Length).TrimStart('\','/')
    $first = ($rel -split '[\\/]', 2)[0]
    if ($first -eq '_registry') { return }
    if ($_.Name -eq 'meta.json') { return }
    $count++
    Write-Host "  [$count] $rel"
}
Write-Host "[$Ns] candidate files: $count (real scan + sha + ledger.json emit happens in C# gate suite)."
