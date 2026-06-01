# Executes Audit V3 deletes. Verifies Law 15 (live requirements.txt exist)
# before any delete. Idempotent. Operates on src\CompletedAlready\.
$ErrorActionPreference = 'Stop'
$repo = 'C:\Projects\BharatContentPipelineV3'
$arch = Join-Path $repo 'src\CompletedAlready'

# --- Law 15 guard ---------------------------------------------------------
$liveSvcs = 'BlenderWorker','DepthService','EnvironmentFactoryService',
            'IndicTtsService','LayerSplitService','LipSyncAnimatorService',
            'LipSyncService','RiggingService'
$missing = @()
foreach ($s in $liveSvcs) {
    $p = Join-Path $repo "src\$s\requirements.txt"
    if (-not (Test-Path $p)) { $missing += $s }
}
if ($missing.Count -gt 0) {
    Write-Error "LAW-15 violation: live requirements.txt missing for: $($missing -join ', '). Abort delete."
    exit 1
}
Write-Host "[Law-15] All 8 live service requirements.txt confirmed present."

if (-not (Test-Path $arch)) { Write-Host "src\CompletedAlready already absent. Nothing to do."; exit 0 }
$count = (Get-ChildItem -Path $arch -Recurse -File).Count
Write-Host "About to delete $count files under: $arch"

Remove-Item -LiteralPath $arch -Recurse -Force
if (Test-Path $arch) { Write-Error "Delete failed."; exit 2 }
Write-Host "Removed src\CompletedAlready\. Files deleted: $count"
