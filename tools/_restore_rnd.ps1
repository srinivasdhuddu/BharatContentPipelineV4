$src = 'C:\Projects\BharatContentPipelineV3\src\CompletedAlready\_moved\R&D'
$dst = 'C:\Projects\BharatContentPipelineV3\R&D'
if (Test-Path $dst) { Write-Host "Destination exists; aborting"; exit 1 }
Move-Item -LiteralPath $src -Destination $dst -Force
Write-Host "Restored R&D to repo root."
(Get-ChildItem $dst -Recurse -File).Count
