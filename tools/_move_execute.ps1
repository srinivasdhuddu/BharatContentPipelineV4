$ErrorActionPreference = 'Stop'
$root = 'C:\Projects\BharatContentPipelineV3'
$exts = @('.md','.txt','.docx')
$aimRoot = (Join-Path $root 'BharatCinemaOSAIM')
$destRoot = (Join-Path $root 'src\CompletedAlready')
$movedRoot = (Join-Path $destRoot '_moved')

if (-not (Test-Path $movedRoot)) { New-Item -ItemType Directory -Path $movedRoot -Force | Out-Null }

$files = Get-ChildItem -Path $root -Recurse -File -Force | Where-Object {
  ($exts -contains $_.Extension.ToLower()) -and
  ($_.Name -ne 'About.md') -and
  ($_.FullName -notmatch '\\\.git\\') -and
  ($_.FullName -notmatch '\\node_modules\\') -and
  ($_.FullName -notmatch '\\\.venv\\') -and
  ($_.FullName -notmatch '\\\.vs\\') -and
  ($_.FullName -notmatch '\\bin\\') -and
  ($_.FullName -notmatch '\\obj\\') -and
  (-not $_.FullName.StartsWith($aimRoot, [System.StringComparison]::OrdinalIgnoreCase)) -and
  (-not $_.FullName.StartsWith($destRoot, [System.StringComparison]::OrdinalIgnoreCase))
}

$moved = 0
$skipped = 0
foreach ($f in $files) {
  $rel = $f.FullName.Substring($root.Length + 1)
  $targetPath = Join-Path $movedRoot $rel
  $targetDir = Split-Path -Path $targetPath -Parent
  if (-not (Test-Path $targetDir)) { New-Item -ItemType Directory -Path $targetDir -Force | Out-Null }
  if (Test-Path $targetPath) {
    Write-Host "SKIP (exists): $rel"
    $skipped++
    continue
  }
  try {
    Move-Item -LiteralPath $f.FullName -Destination $targetPath -Force
    $moved++
  } catch {
    Write-Host "FAIL: $rel -- $_"
  }
}

Write-Host ""
Write-Host "Moved:   $moved"
Write-Host "Skipped: $skipped"
Write-Host "Destination root: $movedRoot"
