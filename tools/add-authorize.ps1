$files = Get-ChildItem -Recurse -Path src -Filter *.cs | Where-Object {
    $_.FullName -match '\\Controllers\\' -and (Get-Content $_.FullName -Raw) -match '\[ApiController\]'
}
$count = 0
$skipped = 0
foreach ($f in $files) {
    $bytes = [System.IO.File]::ReadAllBytes($f.FullName)
    $hasBom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
    $enc = New-Object System.Text.UTF8Encoding($hasBom)
    $content = $enc.GetString($bytes)
    if ($hasBom) { $content = $content.Substring(1) }

    if ($content -match '\[Authorize[\s\(\]]') {
        $skipped++
        continue
    }

    if ($content -notmatch 'using\s+Microsoft\.AspNetCore\.Authorization\s*;') {
        $usingRx = New-Object System.Text.RegularExpressions.Regex '(using\s+[^\r\n;]+;\r?\n)(?!using\s)'
        $content = $usingRx.Replace($content, '$1using Microsoft.AspNetCore.Authorization;' + "`r`n", 1)
    }

    $apiRx = New-Object System.Text.RegularExpressions.Regex '(\r?\n)(\[ApiController\])'
    $content = $apiRx.Replace($content, '$1[Authorize]$1$2', 1)

    [System.IO.File]::WriteAllBytes($f.FullName, $enc.GetPreamble() + $enc.GetBytes($content))
    $count++
}
Write-Host "Patched: $count   Skipped: $skipped   Total: $($files.Count)"
