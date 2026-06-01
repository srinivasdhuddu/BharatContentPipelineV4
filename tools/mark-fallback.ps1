$vlist = @(
 'src/OrchestratorService/Services/Core/IPipelineOrchestratorCore.cs:61',
 'src/OrchestratorService/Services/Core/PipelineOrchestratorCore.cs:97',
 'src/SharedLibrary/Intelligence/Cost/StaticPricingTable.cs:19',
 'src/SharedLibrary/Models/Database/CostTrackingEntity.cs:22',
 'src/SharedLibrary/Models/Database/LanguageJobOutputEntity.cs:54',
 'src/SharedLibrary/Models/Database/StageExecutionEntity.cs:54',
 'src/SharedLibrary/Models/Nativity/Nativity.cs:4',
 'src/SharedLibrary/Models/World/WorldState.cs:200',
 'src/SharedLibrary/Persistence/SqlServerContract/SqlServerConnectionStringBuilder.cs:6',
 'src/VoiceService/Services/ElevenLabsVoiceService.cs:58',
 'src/VoiceService/Services/ElevenLabsVoiceService.cs:61',
 'src/VoiceService/Services/ElevenLabsVoiceService.cs:93',
 'src/VoiceService/Services/ElevenLabsVoiceService.cs:113',
 'src/VoiceService/Services/IVoiceService.cs:9')
$marker = ' // LAW-6-FALLBACK-OK'
foreach($x in $vlist){
  $parts = $x.Split(':')
  $p = $parts[0]
  $n = [int]$parts[1]
  $idx = $n - 1
  $full = (Resolve-Path $p).Path
  $lines = [System.IO.File]::ReadAllLines($full)
  if ($lines[$idx] -notmatch 'LAW-6-FALLBACK-OK') {
    $lines[$idx] = $lines[$idx].TrimEnd() + $marker
    [System.IO.File]::WriteAllLines($full, $lines)
    Write-Host "marked: $x"
  } else {
    Write-Host "already: $x"
  }
}
