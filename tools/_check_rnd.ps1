$root = 'C:\Projects\BharatContentPipelineV3\R&D'
$moved = 'C:\Projects\BharatContentPipelineV3\src\CompletedAlready\_moved\R&D'
Write-Host "ROOT R&D exists: $(Test-Path $root)"
Write-Host "MOVED R&D exists: $(Test-Path $moved)"
Write-Host "--- root contents ---"
if (Test-Path $root) { Get-ChildItem $root -Recurse -File | ForEach-Object { $_.FullName } }
Write-Host "--- moved contents ---"
if (Test-Path $moved) { Get-ChildItem $moved -Recurse -File | ForEach-Object { $_.FullName } }
