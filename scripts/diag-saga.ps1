$key = 'diag-' + (Get-Random)
$body = @{ userId='ext-d'; jobId=$key; producer='external-creator'; createdAtUtc='2026-05-04T12:00:00Z'; recipeHash=('deadbeef'.PadRight(64,'0')); videoContentHash=('vvvv'.PadRight(64,'v')); title='D'; description='d'; tags=@('d'); language='en'; pace='balanced'; tone='neutral'; audience='family'; multilingualHash=('mmmm'.PadRight(64,'m')); parallaxHash=('pppp'.PadRight(64,'p')); cinematicHash=('cccc'.PadRight(64,'c')); shots=@(@{durationSeconds=3.0;novelty=0.8;audioEnergy=0.6}); cognitiveSeed=42; epsilonMax=5.0 } | ConvertTo-Json -Depth 6 -Compress
$r = Invoke-WebRequest -Uri http://localhost:5001/api/cil/flow/run -Method POST -Body $body -ContentType 'application/json' -Headers @{ 'Idempotency-Key' = $key } -UseBasicParsing -TimeoutSec 60
Write-Output "REPLAY=$($r.Headers['Idempotency-Replayed']) IDEMKEY=$($r.Headers['Idempotency-Key'])"
Write-Output '--- BODY ---'
Write-Output $r.Content
