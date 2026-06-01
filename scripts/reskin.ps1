$files = @(
  'src/client/src/app/features/jobs/job-detail/job-detail.component.ts',
  'src/client/src/app/features/review/review.component.ts',
  'src/client/src/app/features/analytics/analytics.component.ts',
  'src/client/src/app/features/music-library/music-library.component.ts',
  'src/client/src/app/features/characters/characters.component.ts'
)
foreach ($rel in $files) {
  $f = Join-Path $PSScriptRoot "..\$rel"
  $f = (Resolve-Path $f).Path
  $c = Get-Content $f -Raw
  $orig = $c
  $c = $c -replace 'bg-orange-500 hover:bg-orange-600', 'bg-gradient-to-r from-amber-500 to-fuchsia-500 hover:from-amber-400 hover:to-fuchsia-400'
  $c = $c -replace 'bg-orange-600 hover:bg-orange-700', 'bg-gradient-to-r from-amber-500 to-fuchsia-500 hover:from-amber-400 hover:to-fuchsia-400'
  $c = $c -replace 'text-orange-400 hover:text-orange-300', 'text-amber-300 hover:text-amber-200'
  $c = $c -replace 'text-orange-400', 'text-amber-300'
  $c = $c -replace 'text-orange-500', 'text-amber-300'
  $c = $c -replace 'border-orange-500/50', 'border-amber-400/40'
  $c = $c -replace 'border-orange-500', 'border-amber-400/70'
  $c = $c -replace 'bg-orange-500/10', 'bg-amber-500/10'
  $c = $c -replace 'bg-orange-500/20', 'bg-amber-500/15'
  $c = $c -replace 'bg-orange-900/20', 'bg-amber-500/10'
  $c = $c -replace 'border-orange-800/40', 'border-amber-500/30'
  $c = $c -replace 'bg-orange-500', 'bg-gradient-to-r from-amber-500 to-fuchsia-500'
  $c = $c -replace 'focus:border-orange-500', 'focus:border-amber-400/60'
  $c = $c -replace 'bg-slate-800/50 border border-slate-700/50', 'bg-slate-900/40 backdrop-blur-xl border border-white/10'
  $c = $c -replace 'bg-slate-800 border border-slate-700', 'bg-slate-950/60 border border-white/10'
  $c = $c -replace 'divide-slate-700/40', 'divide-white/5'
  # Extra variants discovered in job-detail etc.
  $c = $c -replace 'ring-orange-500', 'ring-amber-400/60'
  $c = $c -replace 'bg-orange-900/30 text-orange-300', 'bg-amber-500/15 text-amber-300'
  $c = $c -replace 'bg-orange-900/30', 'bg-amber-500/15'
  $c = $c -replace 'text-orange-300', 'text-amber-300'
  $c = $c -replace 'bg-orange-600 text-white', 'bg-gradient-to-r from-amber-500 to-fuchsia-500 text-white'
  $c = $c -replace 'bg-orange-600', 'bg-gradient-to-r from-amber-500 to-fuchsia-500'
  $c = $c -replace 'focus:ring-orange-500', 'focus:ring-amber-400/40'
  $c = $c -replace 'hover:bg-orange-700', 'hover:from-amber-400 hover:to-fuchsia-400'
  $c = $c -replace 'from-orange-500', 'from-amber-500'
  $c = $c -replace 'to-orange-500', 'to-fuchsia-500'
  $c = $c -replace 'via-orange-900/20', 'via-fuchsia-500/10'
  if ($c -ne $orig) {
    Set-Content $f $c -NoNewline
    "[modified] $rel"
  } else {
    "[noop] $rel"
  }
}
