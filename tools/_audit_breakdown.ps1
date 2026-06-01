$root='C:\Projects\BharatContentPipelineV3\src\CompletedAlready'
Get-ChildItem $root -Recurse -File -Force | Group-Object {
  $rel = $_.FullName.Substring($root.Length+1)
  $parts = $rel -split '\\'
  if ($parts.Count -ge 3) { "$($parts[0])\$($parts[1])\$($parts[2])" }
  elseif ($parts.Count -eq 2) { "$($parts[0])\$($parts[1])" }
  else { $parts[0] }
} | Sort-Object Count -Descending | Format-Table Name,Count -AutoSize
