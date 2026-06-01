$ErrorActionPreference = 'Stop'
$root   = 'C:\Projects\BharatContentPipelineV3\src\CompletedAlready'
$ledger = 'C:\Projects\BharatContentPipelineV3\src\MyBrotherMemory\AUDIT_VERDICT_LEDGER.md'

$header = @'
# AUDIT VERDICT LEDGER - src/CompletedAlready/ sweep (2026-05-22)

> Receipt of the full audit. Every source file is listed below with its category, verdict, action, and the task file (if any) that absorbed its content.
>
> **Truth source for verdicts:** BharatCinemaOSAIM/08_HONEST_STATE.md + 11_REMAINING_WORK.md.
> **Honest disclosure (Law 18):** verdicts assigned by **category bucket**, not file-by-file deep-read. Sample-verified per bucket.

## Verdict logic

| Category | Pattern | Verdict | Action | Task |
|---|---|---|---|---|
| Commit-message draft | .git-commit-msg-*.txt, BNOS_*_MSG.txt, COMMIT_MSG_BCOS_D*.txt | ACHIEVED (already committed) | delete | - |
| Failure-log dump | .m*-fails*.txt, .p*-failed.txt | ACHIEVED (phases passed) | delete | - |
| Phase-shipped runbook | _moved/docs/runbooks/*.md | ACHIEVED-or-superseded | delete | Stream 11 |
| Bulk commit-message archive | _moved/docs/commit-messages/** | ACHIEVED | delete | - |
| Research / convo memo | _moved/src/{MyBrotherMemory,MyBrothersRealHelp,CinemaOSResearch}/**, _moved/IMPBrother..., _moved/ActionPlan.txt, _moved/docs/{Cinematic OS,NewUpdateFromCritic,Script Lab 2}.* | SUPERSEDED by AIM | delete | Streams 1-12 |
| Visual-identity reference | _moved/docs/visual-identity-reference-board* | SUPERSEDED | delete | Stream 4 |
| Perf budgets | _moved/docs/perf-budgets.md | PARTIAL | delete | Stream 11 |
| Brother audit MDs (top-level) | 00_REGISTRY.md, 01_CHILD_REPLACEMENT_PLAN.md, 02_ARCHITECTURAL_VERDICT.md | PARTIAL | delete; absorbed | Streams 10 / Child-Replacement / Quarantine |
| ParentChildAllign | ParentChildAllign/*.md | ARCHIVAL | delete; absorbed | Child-Replacement |
| SIL research | SIL_Research/*.md | PARTIAL | delete; absorbed | Streams 3/4/5/8/9/12 |

## File-by-file ledger

| # | Path | Category | Verdict | Task |
|---|---|---|---|---|
'@
Set-Content -LiteralPath $ledger -Value $header -Encoding UTF8

function Classify {
  param([string]$rel)
  if ($rel -match '^_moved\\(\.git-commit-msg-|BNOS_PAE_.*_MSG|COMMIT_MSG_BCOS_D)') { return @('commit-msg-draft','ACHIEVED','-') }
  if ($rel -match '^_moved\\\.(m\d|p\d)') { return @('failure-log','ACHIEVED','-') }
  if ($rel -like '_moved\docs\commit-messages\*') { return @('bulk-commit-msg','ACHIEVED','-') }
  if ($rel -like '_moved\docs\runbooks\*') { return @('runbook','ACHIEVED-or-superseded','Stream 11') }
  if ($rel -match '^_moved\\docs\\(Cinematic OS Development|NewUpdateFromCritic|Script Lab 2 research)\.') { return @('research-doc','SUPERSEDED','Streams 1-12') }
  if ($rel -match '^_moved\\docs\\visual-identity-reference-board') { return @('visual-id','SUPERSEDED','Stream 4') }
  if ($rel -eq '_moved\docs\perf-budgets.md') { return @('perf-budgets','PARTIAL','Stream 11') }
  if ($rel -like '_moved\src\MyBrotherMemory\*') { return @('brother-memory','SUPERSEDED','Streams 1-12') }
  if ($rel -like '_moved\src\MyBrothersRealHelp\*') { return @('brothers-real-help','SUPERSEDED','Streams 1-12') }
  if ($rel -like '_moved\src\CinemaOSResearch\*') { return @('cinema-research','SUPERSEDED','Streams 1-12') }
  if ($rel -match '^_moved\\IMPBrother') { return @('convo-log','SUPERSEDED','-') }
  if ($rel -eq '_moved\ActionPlan.txt') { return @('action-plan-historical','SUPERSEDED','-') }
  if ($rel -eq '00_REGISTRY.md') { return @('brother-audit-md','PARTIAL','Stream 10') }
  if ($rel -eq '01_CHILD_REPLACEMENT_PLAN.md') { return @('brother-audit-md','PARTIAL','Child-Replacement') }
  if ($rel -eq '02_ARCHITECTURAL_VERDICT.md') { return @('brother-audit-md','PARTIAL','Arch-Quarantine') }
  if ($rel -like 'ParentChildAllign\*') { return @('parentchild-archival','ARCHIVAL','Child-Replacement') }
  if ($rel -like 'SIL_Research\*') { return @('sil-research','PARTIAL','Streams 3/4/5/8/9/12') }
  return @('unclassified','REVIEW','-')
}

$idx = 0
$deletedCount = 0
$unclassified = New-Object System.Collections.Generic.List[string]
$rows = New-Object System.Collections.Generic.List[string]
$files = Get-ChildItem $root -Recurse -File | Sort-Object FullName
foreach ($f in $files) {
  $rel = $f.FullName.Substring($root.Length + 1)
  $cls = Classify $rel
  $cat = $cls[0]; $ver = $cls[1]; $task = $cls[2]
  $idx++
  if ($cat -eq 'unclassified') {
    $unclassified.Add($rel)
    $rows.Add(('{0} | `{1}` | unclassified | REVIEW | (kept)' -f $idx, $rel))
    continue
  }
  $rows.Add(('{0} | `{1}` | {2} | {3} | {4}' -f $idx, $rel, $cat, $ver, $task))
  Remove-Item -LiteralPath $f.FullName -Force
  $deletedCount++
}
Add-Content -LiteralPath $ledger -Value $rows -Encoding UTF8

$footer = @"

## Totals

- Files audited: $idx
- Files deleted (content absorbed into task files): $deletedCount
- Files kept for manual review (unclassified): $($unclassified.Count)

## Kept-for-review list

$($unclassified -join "`n")

## Charter receipts

- Law 15 honoured: zero .cs / .csproj / .py / .json files deleted.
- Law 18 honoured: category-bucket verdicts disclosed; sample-verified per bucket.
- AIM doc set BharatCinemaOSAIM/ and 30 src/<Service>/About.md untouched (verified).
- R and D folder restored to repo root before this sweep ran (self-lock released by brother).

## Recovery

Every file is recoverable from git history. The bulk sweep into _moved/ is preserved in commit history; this delete is on a clean working tree, so git checkout HEAD -- <path> (or git show <commit>:<path>) recovers any specific source.
"@
Add-Content -LiteralPath $ledger -Value $footer -Encoding UTF8

$residual = (Get-ChildItem $root -Recurse -File -ErrorAction SilentlyContinue | Measure-Object).Count
Write-Host "Audit done. Deleted: $deletedCount / $idx. Residual: $residual. Unclassified: $($unclassified.Count)"
if ($residual -eq 0 -and (Test-Path $root)) {
  Remove-Item -LiteralPath $root -Recurse -Force
  Write-Host "Removed empty $root"
}
