# Restore code-adjacent files swept by error, delete generated artefacts.
$root  = 'C:\Projects\BharatContentPipelineV3\src\CompletedAlready\_moved'
$repo  = 'C:\Projects\BharatContentPipelineV3'

# Restore list (relative to $root -> relative to $repo)
$restore = @(
  'src\BlenderWorker\requirements.txt',
  'src\DepthService\requirements.txt',
  'src\EnvironmentFactoryService\requirements.txt',
  'src\IndicTtsService\requirements.txt',
  'src\LayerSplitService\requirements.txt',
  'src\LipSyncAnimatorService\requirements.txt',
  'src\LipSyncService\requirements.txt',
  'src\RiggingService\requirements.txt',
  'samples\phase-a-smoke\README.md',
  'samples\phase-a-smoke\frame-hashes.txt',
  'samples\phase-a4\README.md',
  'samples\phase-a5\README.md',
  'assets\bgm\motifs\README.md'
)
$restored = 0
foreach ($rel in $restore) {
  $src = Join-Path $root $rel
  $dst = Join-Path $repo $rel
  if (-not (Test-Path $src)) { Write-Host "MISSING-SRC: $rel"; continue }
  if (Test-Path $dst) { Write-Host "SKIP-EXISTS: $rel"; continue }
  $dir = Split-Path $dst -Parent
  if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
  Move-Item -LiteralPath $src -Destination $dst -Force
  $restored++
}
Write-Host "Restored $restored code-adjacent files"

# Delete generated/diagnostic artefacts (ACHIEVED, no task needed)
$deleteGenerated = @(
  'src\rcos-client\dist\rcos-client\3rdpartylicenses.txt',
  'tests\operator-watch\screenshots\kan-34\verdict.txt',
  'scripts\diag-output.txt'
)
$deleted = 0
foreach ($rel in $deleteGenerated) {
  $p = Join-Path $root $rel
  if (Test-Path $p) {
    Remove-Item -LiteralPath $p -Force
    $deleted++
  }
}
Write-Host "Deleted $deleted generated artefacts"
