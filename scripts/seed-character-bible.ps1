# Cinema OS A.3 (KAN-10) — Character bible seeder.
#
# Populates C:\BharatPipeline\assets\bible.json with 14 canonical mythology
# characters: 10 deities + Narrator + 3 generic side-characters. The bible.json
# format matches the AssetBibleService schema { version, characters[], environments[] }.
#
# Usage:  .\scripts\seed-character-bible.ps1
#         .\scripts\seed-character-bible.ps1 -Root D:\bharat\assets

[CmdletBinding()]
param(
    [string]$Root = "C:\BharatPipeline\assets"
)

$ErrorActionPreference = "Stop"
$biblePath = Join-Path $Root "bible.json"

if (-not (Test-Path $Root)) { New-Item -ItemType Directory -Path $Root -Force | Out-Null }

$characters = @(
    @{ id="krishna"; name="Krishna";
       physicalDescription="youthful Indian male deity, blue-toned skin, expressive lotus eyes, gentle smile, slim athletic build, four-finger flute hand pose";
       clothing="bright yellow silk dhoti, ornate gold jewellery, peacock-feather crown, garland of forest flowers";
       distinctiveFeatures="peacock feather, holding bansuri flute, divine glow, mark of vishnu on forehead";
       defaultLora="ravi_varma" },
    @{ id="arjuna"; name="Arjuna";
       physicalDescription="young Indian warrior prince in his twenties, athletic, sharp jawline, intense focused gaze, tied dark hair";
       clothing="silver-grey warrior tunic, leather chestplate, archer's quiver, bracers";
       distinctiveFeatures="Gandiva longbow, kshatriya tilaka, focused expression";
       defaultLora="ravi_varma" },
    @{ id="rama"; name="Rama";
       physicalDescription="dignified Indian male deity, blue-green skin, calm noble expression, long dark wavy hair, broad shoulders";
       clothing="ascetic forest attire of bark and saffron cloth, simple gold ornaments";
       distinctiveFeatures="kodanda longbow, vishnu mark on forehead, serene gaze";
       defaultLora="ravi_varma" },
    @{ id="sita"; name="Sita";
       physicalDescription="graceful Indian female deity, fair complexion, long dark hair, gentle compassionate eyes";
       clothing="rich red and gold sari, ornate temple jewellery, jasmine flowers in hair";
       distinctiveFeatures="lotus motif jewellery, serene maternal expression";
       defaultLora="ravi_varma" },
    @{ id="hanuman"; name="Hanuman";
       physicalDescription="powerful vanara monkey deity, muscular build, golden-orange fur, intelligent piercing eyes";
       clothing="loincloth and gold belt, mace at side";
       distinctiveFeatures="gada mace, devotional gesture, leaping warrior pose";
       defaultLora="ravi_varma" },
    @{ id="shiva"; name="Shiva";
       physicalDescription="ascetic Indian male deity, ash-smeared skin, third eye on forehead, jata matted hair piled with crescent moon";
       clothing="tiger skin around waist, rudraksha beads, snake around neck";
       distinctiveFeatures="trishula trident, damaru drum, ganga flowing from hair";
       defaultLora="ravi_varma" },
    @{ id="vishnu"; name="Vishnu";
       physicalDescription="four-armed Indian male deity, blue-toned skin, regal dignified expression";
       clothing="yellow silk pitambara, gold and emerald ornaments, vaijayanti garland";
       distinctiveFeatures="conch shankha, discus sudarshana chakra, mace gada, lotus padma";
       defaultLora="ravi_varma" },
    @{ id="lakshmi"; name="Lakshmi";
       physicalDescription="serene Indian female deity, golden complexion, lotus eyes, four arms, gentle smile";
       clothing="red and gold silk sari, heavy gold jewellery, lotus crown";
       distinctiveFeatures="lotus flowers in two hands, gold coins flowing from palm, owl mount";
       defaultLora="ravi_varma" },
    @{ id="durga"; name="Durga";
       physicalDescription="powerful Indian female warrior deity, fierce serene face, eight arms, riding a tiger";
       clothing="red and gold warrior sari, golden armour, ornate crown";
       distinctiveFeatures="trishul, sword, conch, lotus, bow, multiple weapons in eight hands, lion or tiger mount";
       defaultLora="ravi_varma" },
    @{ id="ganesha"; name="Ganesha";
       physicalDescription="elephant-headed Indian deity, single tusk broken, plump cheerful body, four arms";
       clothing="red dhoti, gold belt, garland of marigolds";
       distinctiveFeatures="modaka sweet in trunk, axe, lotus, mouse mount, large gentle eyes";
       defaultLora="ravi_varma" },
    @{ id="narrator"; name="Narrator";
       physicalDescription="warm Indian woman in her thirties, intelligent expressive eyes, calm authoritative bearing";
       clothing="elegant cream and gold silk sari, single strand of pearls";
       distinctiveFeatures="storyteller posture, gentle informative gaze";
       defaultLora="ravi_varma" },
    @{ id="generic_male_elder"; name="Generic Elder Male";
       physicalDescription="weathered Indian elder, white beard, kind wise eyes, gentle stoop";
       clothing="simple white dhoti and shawl, prayer beads";
       distinctiveFeatures="walking stick, brass kalash";
       defaultLora="ravi_varma" },
    @{ id="generic_female_elder"; name="Generic Elder Female";
       physicalDescription="dignified Indian elder woman, silver hair tied back, warm wrinkled face";
       clothing="modest cotton sari, traditional bangles";
       distinctiveFeatures="kumkum tilaka, warm welcoming smile";
       defaultLora="ravi_varma" },
    @{ id="generic_warrior"; name="Generic Warrior";
       physicalDescription="anonymous Indian foot-soldier, alert posture, weathered face, scarred arms";
       clothing="brass-studded leather armour, conical helmet, kshatriya tunic";
       distinctiveFeatures="curved khanda sword, round wooden shield";
       defaultLora="ravi_varma" },
    @{ id="generic_villager"; name="Generic Villager";
       physicalDescription="hardworking Indian farmer, sun-darkened skin, sinewy build";
       clothing="off-white dhoti, simple gamcha, calloused bare feet";
       distinctiveFeatures="brass water pot, sickle";
       defaultLora="ravi_varma" }
)

$existing = $null
if (Test-Path $biblePath) {
    try { $existing = Get-Content $biblePath -Raw | ConvertFrom-Json } catch { $existing = $null }
}

$bible = if ($null -ne $existing) { $existing } else { @{ version = 1; characters = @(); environments = @() } }
if ($null -eq $bible.characters) { $bible | Add-Member -NotePropertyName characters -NotePropertyValue @() -Force }
if ($null -eq $bible.environments) { $bible | Add-Member -NotePropertyName environments -NotePropertyValue @() -Force }

$existingIds = @{}
foreach ($c in $bible.characters) { if ($c.id) { $existingIds[$c.id] = $true } }

$added = 0
$updated = 0
$result = @()
foreach ($c in $bible.characters) {
    $matched = $characters | Where-Object { $_.id -eq $c.id } | Select-Object -First 1
    if ($matched) {
        $result += $matched
        $updated++
    }
    else { $result += $c }
}
foreach ($c in $characters) {
    if (-not $existingIds.ContainsKey($c.id)) {
        $result += $c
        $added++
    }
}

$bible.characters = $result
$bible | ConvertTo-Json -Depth 8 | Set-Content -Path $biblePath -Encoding UTF8

Write-Host ("Character bible seeded at {0}" -f $biblePath) -ForegroundColor Cyan
Write-Host ("  added={0}  updated={1}  total={2}" -f $added, $updated, $bible.characters.Count) -ForegroundColor Yellow
