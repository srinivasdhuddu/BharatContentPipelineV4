$req = @{
  topic = 'The Story of the Indian Banyan Tree'
  niche = 7
  toneStyle = 'Educational, warm, respectful'
  primaryLanguage = 0
  durationMinutes = 5
  renderMode = 0
} | ConvertTo-Json -Compress
try {
  $r = Invoke-WebRequest -Uri http://localhost:5000/api/pipeline/jobs -Method POST -Body $req -ContentType 'application/json' -UseBasicParsing -TimeoutSec 30
  "STATUS=$($r.StatusCode)"
  $r.Content
} catch {
  'ERR: ' + $_.Exception.Message
  if ($_.Exception.Response) {
    $sr = New-Object IO.StreamReader($_.Exception.Response.GetResponseStream())
    'BODY: ' + $sr.ReadToEnd()
  }
}
