$srcRoot = 'C:\Projects\BharatContentPipelineV3\src\CompletedAlready\_moved\R&D'
$dstRoot = 'C:\Projects\BharatContentPipelineV3\R&D'
$files = Get-ChildItem $srcRoot -Recurse -File
$count = 0
foreach ($f in $files) {
  $rel = $f.FullName.Substring($srcRoot.Length + 1)
  $dst = Join-Path $dstRoot $rel
  $dstDir = Split-Path $dst -Parent
  if (-not (Test-Path $dstDir)) { New-Item -ItemType Directory -Path $dstDir -Force | Out-Null }
  if (Test-Path $dst) {
    Write-Host "SKIP (already at dest): $rel"
  } else {
    Move-Item -LiteralPath $f.FullName -Destination $dst -Force
    $count++
  }
}
Write-Host "Moved back: $count files"
# Remove the now-empty _moved/R&D tree
if (Test-Path $srcRoot) {
  $remaining = Get-ChildItem $srcRoot -Recurse -File | Measure-Object | Select-Object -ExpandProperty Count
  if ($remaining -eq 0) {
    Remove-Item -LiteralPath $srcRoot -Recurse -Force
    Write-Host "Removed empty $srcRoot"
  } else {
    Write-Host "WARN: $remaining files still in $srcRoot"
  }
}
