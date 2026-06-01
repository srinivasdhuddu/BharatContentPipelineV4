$root = 'C:\Projects\BharatContentPipelineV3'
$exts = @('.md','.txt','.docx')
$aimRoot = (Join-Path $root 'BharatCinemaOSAIM')
$destRoot = (Join-Path $root 'src\CompletedAlready')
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
"Total: $($files.Count)"
$files | Group-Object Extension | Sort-Object Count -Descending | Format-Table Name,Count -AutoSize
$files | ForEach-Object {
  $rel = $_.FullName.Substring($root.Length+1)
  if ($rel -match '^([^\\]+)') { $matches[1] } else { '<root>' }
} | Group-Object | Sort-Object Count -Descending | Format-Table Name,Count -AutoSize
