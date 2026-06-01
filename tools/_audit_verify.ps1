Write-Host "=== MyBrotherMemory contents ==="
Get-ChildItem 'C:\Projects\BharatContentPipelineV3\src\MyBrotherMemory' -File | Select-Object Name, Length | Format-Table -AutoSize
Write-Host "=== CompletedAlready exists? ==="
Test-Path 'C:\Projects\BharatContentPipelineV3\src\CompletedAlready'
Write-Host "=== AIM doc set file count ==="
(Get-ChildItem 'C:\Projects\BharatContentPipelineV3\BharatCinemaOSAIM' -File | Measure-Object).Count
Write-Host "=== About.md count ==="
(Get-ChildItem 'C:\Projects\BharatContentPipelineV3\src' -Recurse -Filter About.md | Measure-Object).Count
Write-Host "=== FirstMovie quarantine files ==="
Get-ChildItem 'C:\Projects\BharatContentPipelineV3\src' -Recurse -File -Filter 'FirstMovie*.cs' | ForEach-Object { $_.FullName }
Write-Host "=== R&D files ==="
(Get-ChildItem 'C:\Projects\BharatContentPipelineV3\R&D' -Recurse -File | Measure-Object).Count
