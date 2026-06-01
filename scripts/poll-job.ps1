$jobId = 'e7b9cd11-aa16-4d1e-b549-481e82115152'
if ($args.Count -ge 1) { $jobId = $args[0] }
$max = 60
for ($i = 0; $i -lt $max; $i++) {
  try {
    $r = Invoke-WebRequest -Uri ("http://localhost:5000/api/pipeline/jobs/" + $jobId) -UseBasicParsing -TimeoutSec 15
    $j = $r.Content | ConvertFrom-Json
    $d = $j.data
    $stages = ($d.languageVariants | ForEach-Object { "$($_.language):script=$($_.scriptStatus)/trans=$($_.translationStatus)/voice=$($_.voiceStatus)/video=$($_.videoStatus)/upload=$($_.uploadStatus)" }) -join '  |  '
    "[$i] status=$($d.status) content=$($d.contentStatus) :: $stages"
    if ($d.status -eq 'Completed' -or $d.status -eq 'Failed' -or $d.status -eq 4 -or $d.status -eq 5) { break }
  } catch {
    "[$i] ERR: $($_.Exception.Message)"
  }
  Start-Sleep -Seconds 10
}
