# Emits per-file verdict ledger for every file under src/CompletedAlready/.
$ErrorActionPreference = 'Stop'
$repo  = 'C:\Projects\BharatContentPipelineV3'
$root  = Join-Path $repo 'src\CompletedAlready'
$out   = Join-Path $repo 'src\MyBrotherMemory\AUDIT_VERDICT_LEDGER_V2.md'

function Verdict-For($rel) {
    $r = '/' + $rel.ToLower().Replace('\','/')
    if ($r -match '/_moved/src/([^/]+)/requirements\.txt$') { return 'dup-requirements' }
    if ($r -match '\.docx$')                                { return 'noise-docx-binary' }
    if ($r -match '\.extracted\.txt$')                      { return 'dup-extracted-twin' }
    if ($r -match '/docs/runbooks/')                        { return 'noise-runbook-dup' }
    if ($r -match '3rdpartylicenses\.txt$')                 { return 'noise-generated' }
    if ($r -match 'diag-output\.txt$')                      { return 'noise-generated' }
    if ($r -match '/verdict\.txt$')                         { return 'noise-generated' }
    if ($r -match '/scripts/.*\.txt$')                      { return 'noise-generated' }
    if ($r -match 'commit-msg|_msg\.txt$|_commit_msg\.txt$|_msg_v\d+\.txt$') { return 'noise-commit-draft' }
    if ($r -match '/(fails|fails-clean|failed)\.txt$')      { return 'noise-fail-log' }
    if ($r -match '-fails(-clean)?\.txt$|-failed\.txt$')    { return 'noise-fail-log' }
    if ($r -match '/sil_research/')                         { return 'absorbed-task' }
    if ($r -match '/mybrothersrealhelp/bharatcinemaos/')    { return 'absorbed-aim' }
    if ($r -match '/mybrothersrealhelp/brothersqualityandbudgetinnovation/') { return 'absorbed-aim' }
    if ($r -match '/mybrothersrealhelp/')                   { return 'absorbed-aim' }
    if ($r -match '/mybrothermemory/')                      { return 'historical-process' }
    if ($r -match '/cinemaosresearch/')                     { return 'absorbed-aim' }
    if ($r -match '/parentchildallign/')                    { return 'absorbed-aim' }
    if ($r -match '/r&d/')                                  { return 'historical-process' }
    if ($r -match '/_moved/docs/')                          { return 'historical-process' }
    if ($r -match '/_moved/samples/')                       { return 'historical-process' }
    if ($r -match '/_moved/assets/')                        { return 'historical-process' }
    if ($r -match '/_moved/tests/')                         { return 'noise-generated' }
    if ($r -match '/_moved/rcos-client/')                   { return 'noise-generated' }
    if ($r -match '/_moved/operator-watch')                 { return 'noise-generated' }
    if ($r -match '/00_registry\.md$|/01_child_replacement_plan\.md$|/02_architectural_verdict\.md$') { return 'historical-process' }
    if ($r -match '/_moved/.*\.md$')                        { return 'historical-process' }
    if ($r -match '/_moved/.*\.txt$')                       { return 'noise-commit-draft' }
    return 'historical-process'
}

$files = Get-ChildItem -Path $root -Recurse -File | Sort-Object FullName
$rows = foreach ($f in $files) {
    $rel = $f.FullName.Substring($root.Length + 1)
    [pscustomobject]@{
        Path    = 'src\CompletedAlready\' + $rel
        Verdict = (Verdict-For $rel)
    }
}

# Truncate any previously-appended generated section so re-runs are idempotent.
$existing = Get-Content $out -Raw
$marker = "`r`n## Verdict summary (counts)"
$idx = $existing.IndexOf($marker)
if ($idx -ge 0) { Set-Content -Path $out -Value $existing.Substring(0, $idx) -NoNewline -Encoding UTF8 }

$sw = New-Object System.IO.StreamWriter($out, $true, [System.Text.UTF8Encoding]::new($false))
try {
    $sw.WriteLine("")
    $sw.WriteLine("## Verdict summary (counts)")
    $sw.WriteLine("")
    $sw.WriteLine("| Verdict | Count |")
    $sw.WriteLine("|---|---:|")
    $rows | Group-Object Verdict | Sort-Object Count -Descending | ForEach-Object {
        $sw.WriteLine("| ``$($_.Name)`` | $($_.Count) |")
    }
    $sw.WriteLine("| **TOTAL** | **$($rows.Count)** |")
    $sw.WriteLine("")
    $sw.WriteLine("## Per-file table")
    $sw.WriteLine("")
    $sw.WriteLine("| # | Path | Verdict |")
    $sw.WriteLine("|---:|---|---|")
    $i = 0
    foreach ($r in $rows) {
        $i++
        $p = $r.Path -replace '\|','\|'
        $sw.WriteLine("| $i | ``$p`` | ``$($r.Verdict)`` |")
    }
} finally { $sw.Dispose() }

Write-Host "Wrote $($rows.Count) rows to $out"
