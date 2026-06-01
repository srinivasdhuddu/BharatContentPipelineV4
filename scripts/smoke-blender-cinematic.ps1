$ErrorActionPreference = 'Stop'
$body = @{
  sourceJobId         = 'smoke1'
  envBlendPath        = '/app/media/environments/kurukshetra_dawn/template.blend'
  characterBlendPaths = @('/app/media/firstmovie/rigging/narrator.rigged.blend')
  outputMp4Path       = '/app/media/firstmovie/cinematic3d/smoke1.mp4'
  durationSec         = 2.0
  fps                 = 24
  widthPx             = 640
  heightPx            = 360
  lighting            = 'rim-golden'
  lensMm              = 50.0
  cameraPreset        = 'establishing'
} | ConvertTo-Json
$sw = [System.Diagnostics.Stopwatch]::StartNew()
try {
  $r = Invoke-RestMethod -Uri 'http://localhost:5027/render/cinematic' -Method POST -Body $body -ContentType 'application/json' -TimeoutSec 1800
  $sw.Stop()
  Write-Host ("OK in {0:N1}s" -f $sw.Elapsed.TotalSeconds)
  $r | ConvertTo-Json -Depth 6
} catch {
  $sw.Stop()
  Write-Host ("FAIL after {0:N1}s: {1}" -f $sw.Elapsed.TotalSeconds, $_.Exception.Message)
  if ($_.ErrorDetails) { Write-Host $_.ErrorDetails.Message }
  if ($_.Exception.Response) {
    $rs = $_.Exception.Response.GetResponseStream()
    if ($rs) { $sr = New-Object System.IO.StreamReader($rs); Write-Host $sr.ReadToEnd() }
  }
  exit 1
}
