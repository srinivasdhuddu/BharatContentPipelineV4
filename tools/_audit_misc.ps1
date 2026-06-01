$root='C:\Projects\BharatContentPipelineV3\src\CompletedAlready\_moved'
Write-Host "=== src/<services> non-research ==="
Get-ChildItem "$root\src" -Recurse -File | Where-Object { $_.FullName -notmatch 'MyBrotherMemory|MyBrothersRealHelp|CinemaOSResearch' } | ForEach-Object { $_.FullName.Substring($root.Length+1) }
Write-Host ""
Write-Host "=== samples/tests/scripts/assets ==="
$paths = @("$root\samples","$root\tests","$root\scripts","$root\assets")
foreach ($p in $paths) {
  if (Test-Path $p) { Get-ChildItem $p -Recurse -File | ForEach-Object { $_.FullName.Substring($root.Length+1) } }
}
