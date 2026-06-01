$body = @{
  userId='ext-smoke-user'; jobId='smoke-1'; producer='external-creator';
  createdAtUtc='2026-05-04T12:00:00Z';
  recipeHash=('deadbeef'.PadRight(64,'0'));
  videoContentHash=('vvvv'.PadRight(64,'v')); title='Smoke'; description='smoke'; tags=@('smoke');
  language='en'; pace='balanced'; tone='neutral'; audience='family';
  multilingualHash=('mmmm'.PadRight(64,'m')); parallaxHash=('pppp'.PadRight(64,'p')); cinematicHash=('cccc'.PadRight(64,'c'));
  shots=@(@{durationSeconds=3.0;novelty=0.8;audioEnergy=0.6},@{durationSeconds=2.5;novelty=0.5;audioEnergy=0.4});
  cognitiveSeed=42; epsilonMax=5.0
} | ConvertTo-Json -Depth 6 -Compress
try {
  $r = Invoke-WebRequest -Uri http://localhost:5001/api/cil/flow/run -Method POST -Body $body -ContentType 'application/json' -Headers @{ 'Idempotency-Key' = 'smoke-1' } -UseBasicParsing -TimeoutSec 60
  "STATUS=$($r.StatusCode) REPLAY=$($r.Headers['Idempotency-Replayed']) IDEMKEY=$($r.Headers['Idempotency-Key'])"
  $j = $r.Content | ConvertFrom-Json
  "SUCCESS=$($j.success) STEPS=$($j.steps.Count) BUNDLE=$($j.cognitiveBundleHash) PROV=$($j.provenance.cognitiveBundleHash) STRUCT=$($j.provenance.structuralBindingOk) HASHOK=$($j.verification.hashMatches) SIGOK=$($j.verification.signatureValid) OVERALL=$($j.verification.overallValid)"
  $j.steps | ForEach-Object { "  $($_.step): ok=$($_.ok) :: $($_.reason)" }
} catch {
  'ERR: ' + $_.Exception.Message
  if ($_.Exception.Response) {
    $sr = New-Object IO.StreamReader($_.Exception.Response.GetResponseStream())
    'BODY: ' + $sr.ReadToEnd()
  }
}
