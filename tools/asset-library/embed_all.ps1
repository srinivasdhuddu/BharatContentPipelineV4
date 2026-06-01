# AL5 — CLIP-embedding backfill job (PowerShell wrapper).
#
# Walks ${env:BHARAT_ASSETS}\_registry\ledger.json (produced by AL2), and
# for each entry that does not yet have a CLIP embedding on disk, computes
# one and writes it to {root}\_registry\clip\{sha256}.f32 (binary little-
# endian float32, length = 512).
#
# Idempotency: an entry whose .f32 already exists AND whose byte length is
# 512 * 4 = 2048 is skipped.  The script is safe to re-run; it never deletes.
#
# Honest verdict: the production embedder is ONNX-Runtime CLIP-ViT-B/32; this
# wrapper invokes the C# `LocalClipEmbedder` (deterministic hash projection)
# until that ONNX wiring lands at AL10.  The on-disk format is identical so a
# future rebuild is a `Remove-Item` of {root}\_registry\clip\ + a re-run.
#
# Reason-trace Ns="asset.search.clip.backfill".  Charter rule #2 honoured —
# no -Force / -Confirm bypass.  Deterministic, replayable.

[CmdletBinding()]
param(
    [string]$Root = $(if ($env:BHARAT_ASSETS) { $env:BHARAT_ASSETS } else { 'C:\BharatPipeline\assets' }),
    [switch]$WhatIf
)

$ErrorActionPreference = 'Stop'
$Ns = 'asset.search.clip.backfill'

$ledgerPath = Join-Path $Root '_registry/ledger.json'
$clipDir    = Join-Path $Root '_registry/clip'

if (-not (Test-Path -LiteralPath $ledgerPath -PathType Leaf)) {
    Write-Error "[$Ns] ledger missing: $ledgerPath -- run scan_fs.ps1 first"
    exit 1
}
if (-not (Test-Path -LiteralPath $clipDir)) {
    if ($WhatIf) {
        Write-Host "[$Ns] would create $clipDir"
    } else {
        New-Item -ItemType Directory -Path $clipDir | Out-Null
    }
}

$ledger = Get-Content -LiteralPath $ledgerPath -Raw | ConvertFrom-Json
if (-not $ledger.entries) {
    Write-Error "[$Ns] ledger.entries missing"
    exit 1
}

# Locate the SharedLibrary so we can call LocalClipEmbedder via Add-Type-style host.
# We invoke the deterministic embedder by spawning a one-shot dotnet process that
# loads the assembly and writes a .f32 blob.  This avoids forcing the operator to
# install ONNX-Runtime into the powershell session.
$repoRoot   = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$embedTool  = Join-Path $repoRoot 'tools/asset-library/_embed_one.csx'

if (-not (Test-Path -LiteralPath $embedTool)) {
    @'
// AL5 backfill — single-asset embedder shim.  Reads stdin (one path per line),
// writes {root}/_registry/clip/{sha}.f32 for each.  Args: <repo-root> <sha> <text>.
#r "../../src/SharedLibrary/bin/Debug/net10.0/SharedLibrary.dll"
using System;
using System.IO;
using SharedLibrary.Intelligence.Assets.V2.Clip;
var args = Environment.GetCommandLineArgs();
var clipDir = args[1];
var sha = args[2];
var text = args[3];
var emb = LocalClipEmbedder.Embed(text);
var dest = Path.Combine(clipDir, sha + ".f32");
using var fs = File.Create(dest);
using var bw = new BinaryWriter(fs);
foreach (var f in emb.Vector) bw.Write(f);
'@ | Set-Content -LiteralPath $embedTool -Encoding UTF8
}

$total   = $ledger.entries.Count
$skipped = 0
$written = 0

foreach ($entry in $ledger.entries) {
    $sha    = $entry.sha256
    $name   = $entry.name
    $kind   = $entry.kind
    $bcp47  = $entry.bcp47
    $cuesArr = @()
    if ($entry.culturalCues) { $cuesArr = @($entry.culturalCues | Sort-Object) }
    $text = "kind=$kind bcp47=$bcp47 name=$name style=default cues=[$($cuesArr -join ',')]"

    $dest = Join-Path $clipDir "$sha.f32"
    if (Test-Path -LiteralPath $dest) {
        $len = (Get-Item -LiteralPath $dest).Length
        if ($len -eq 2048) { $skipped++; continue }
    }

    if ($WhatIf) {
        Write-Host "[$Ns] would embed $sha ($name@$bcp47)"
        continue
    }

    & dotnet script $embedTool -- $clipDir $sha $text 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $dest)) {
        Write-Error "[$Ns] embed failed for $sha"
        exit 1
    }
    $written++
}

Write-Host "[$Ns] total=$total skipped=$skipped written=$written"
