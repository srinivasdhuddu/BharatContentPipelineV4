# `assets/bgm/motifs/` — Real Motif Audio Library

*Phase 1 prelaunch sub-item P1.10 — Real motif library.*
*Reason-trace Ns: `cinema.prelaunch.motif-library`.*

> **Operator-bounded.** The 8 canonical owned motif IDs are pinned in
> code at
> [`SharedLibrary/MotifAssets/MotifAssetManifest.CanonicalMotifIds`](../../src/SharedLibrary/MotifAssets/MotifAssetManifest.cs).
> The actual audio bytes for each motif are a **musician deliverable**
> (composer + DAW + mix engineer) and DO NOT live in this repo. This
> README + the [`manifest.json`](manifest.json) skeleton are the locked
> handoff surface.

---

## Canonical motif IDs (pinned, mirrors `MotifLibrary.Default()`)

| MotifId         | Axis    | Tonality | BaseTempoBpm | BaseDynamics |
|-----------------|---------|----------|--------------|--------------|
| `anger.brass`   | Anger   | modal    | 120          | 0.85         |
| `calm.river`    | Calm    | drone    | 60           | 0.40         |
| `fear.tremor`   | Fear    | minor    | 64           | 0.30         |
| `grief.still`   | Grief   | minor    | 52           | 0.35         |
| `hope.dawn`     | Hope    | major    | 88           | 0.55         |
| `joy.bound`     | Joy     | major    | 112          | 0.65         |
| `tension.coil`  | Tension | modal    | 96           | 0.60         |
| `wonder.arc`    | Wonder  | major    | 80           | 0.50         |

Symbolic DNA (intervals + gesture contour) lives in
[`src/CinemaOS/Music/MotifLibrary.cs`](../../src/CinemaOS/Music/MotifLibrary.cs).
This file is the **audio realisation** of that DNA.

---

## Operator workflow (musician handoff)

1. Composer authors a 20–40 s audio loop per MotifId honouring the
   symbolic DNA above (axis, tonality, tempo, dynamics).
2. Audio engineer normalises to **-16 LUFS**, exports `.ogg`
   (vorbis q=6) at **48 kHz / mono**.
3. Operator computes Blake2b-256 of each audio file:
   ```powershell
   $bytes = [IO.File]::ReadAllBytes("anger.brass.ogg")
   # use any blake2b-256 tool
   ```
4. Operator updates [`manifest.json`](manifest.json) adding one entry
   per MotifId with `relativePath`, `blake2bHashHex`, measured
   `durationSeconds`, measured `measuredBpm`, and a `licenseTag`
   (e.g. `"owned-original"` or `"cc-by-4.0/composer-name"`).
5. Operator signs the manifest receipt via
   `MotifAssetManifestReceiptSigner.Sign(...)` using the prod RSA
   triple (from `IKeyProvider`, P1.5). The signed receipt is the
   provenance attestation.
6. Operator sets `BHARAT_MOTIF_LIBRARY__MANIFEST_PATH` in the prod
   env to the manifest file path; `AddBharatMotifLibrary` will then
   bind `IMotifAssetResolver` to the filesystem resolver and every
   canonical id is resolvable.

---

## Manifest schema (skeleton)

```jsonc
{
  "version":           "1.0.0",
  "generatedAtUtcIso": "<UTC ISO>",
  "entries": [
    {
      "motifId":          "anger.brass",
      "relativePath":     "anger.brass.ogg",
      "blake2bHashHex":   "<64-char hex>",
      "durationSeconds":  28.4,
      "measuredBpm":      120,
      "licenseTag":       "owned-original"
    }
    // ...one entry per canonical MotifId
  ]
}
```

Schema tag: `cinema.bgm.motif-manifest.v1`.

---

## Honest Deferrals (truthful-verdicts vow)

1. **Audio authoring deferred.** The 8 motif `.ogg` files themselves
   are musician deliverables, operator-bounded, NOT a code deliverable.
2. **Loudness / BPM measurement deferred.** Operator-side; tools like
   `ffmpeg ebur128` and `librosa.beat` are the canonical path.
3. **License-clearance deferred.** `licenseTag` is operator-asserted
   text; legal sign-off is P1.14, not P1.10.
4. **Downstream playback deferred.** This sub-item locks the
   *resolution* surface (`IMotifAssetResolver`). Actual playback /
   mixing into a render lives in BgmService + VideoLabService and is
   a separate locked plan.
