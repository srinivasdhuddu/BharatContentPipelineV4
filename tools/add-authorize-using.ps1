$files = Get-ChildItem -Recurse -Path src -Filter *.cs | Where-Object {
    $_.FullName -match '\\Controllers\\' -and (Get-Content $_.FullName -Raw) -match '\[Authorize\]'
}
$count = 0
foreach ($f in $files) {
    $bytes = [System.IO.File]::ReadAllBytes($f.FullName)
    $hasBom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
    $enc = New-Object System.Text.UTF8Encoding($hasBom)
    $content = $enc.GetString($bytes)
    if ($hasBom) { $content = $content.Substring(1) }

    if ($content -match 'using\s+Microsoft\.AspNetCore\.Authorization\s*;') { continue }

    $idx = $content.IndexOf("using ")
    if ($idx -lt 0) { continue }
    $newContent = $content.Substring(0, $idx) + "using Microsoft.AspNetCore.Authorization;`r`n" + $content.Substring($idx)

    [System.IO.File]::WriteAllBytes($f.FullName, $enc.GetPreamble() + $enc.GetBytes($newContent))
    $count++
}
Write-Host "Patched: $count   Total candidates: $($files.Count)"
