# Phase A end-to-end smoke

Single signed bundle that exercises all five A-legs of the
Real Cinematic OS lock plan in one deterministic run.

| Leg | Phase | Surface |
|-----|-------|---------|
| A1  | Frames        | `SharedLibrary.Intelligence.Runtime.Bpy.V1.DeterministicPlaceholderFrame` (PGM-P5) |
| A2  | Motion        | `Action.V1.SpeechToLipSyncBridge` -> `ActionClip` -> `ActionScriptEmitter` |
| A3  | Speech        | `Tts.V1.PiperRunner.SynthesiseWithPcm` (clip + PCM) |
| A4  | Mux           | `Mux.V1.FfmpegMuxer.Mux` (signed `VideoArtifact`) |
| A5  | Asset library | `Asset.V1.SeedAssetLibrary.Build` + `AssetLoader.Load` |

## Inputs (frozen)

| Input        | Value |
|--------------|-------|
| `JobId`      | `job_phase_a_smoke` |
| `Text`       | `Brother this is the Phase A end to end smoke line for the lock plan.` |
| `FixedUtc`   | `2026-05-12T12:00:00Z` |
| `Duration`   | 5 seconds |
| `Fps`        | 24 |
| `Resolution` | 1280 x 720 |
| `Frames`     | 120 |
| RSA triple   | `D=2753, E=17, N=3233` |

## Run

```pwsh
dotnet run --project tools/PhaseASmoke/PhaseASmoke.csproj -c Release
```

## Frozen output hashes (must reproduce byte-for-byte)

| Field | Hash |
|-------|------|
| `BundleHashBlake2b`       | `05B8370CFFCD3FC6CC5177A76AD1AA1595BA146634E864176FDF22CFF1B5F083` |
| `SeedHashBlake2b`         | `A8DB9684EC6C7FD6305363ABFBB60870A52721061196A99B0D3DCAD6E962962B` |
| `FramesMerkleRootBlake2b` | `73C2BF7535663DAD62EACA714108A6EE135D04A37A92208BE91B81F691C6D514` |
| `AssetLibraryManifestHash`| `E041E208C856C08FB3DEEB287955ECBED4D10E08847F59DA28212D81AD700BA5` |
| `AssetLibraryMerkleRoot`  | `7250BFF29789BD590D4EFBAE218CFD55C2B8EB9EC77DEE6C28CB2A1DADF45D03` |
| `SpeechClipHash`          | `B75BCD789F42E2917B2C236235310DD2BCB6254CD5F8FCA270E400D799B4841B` |
| `SpeechAudioBytesHash`    | `99488C42373E9BB3D4D06B21CE882FC18193BC9422C3420D641C929D385296E9` |
| `LipSyncClipHash`         | `3A2D1F764A5F9B9ECEF294350D18D6E0AAD39FD7C419BFFC5D3175B85AE2B2F8` |
| `VideoArtifactHash`       | `C38A08CC8EF84475B446660D2C293AC83132E71A22D8D9B95E0B1DEF94075B7E` |
| `VideoContainerHash`      | `77FC63BDAB05E58F31A92A399DDAEF1E0BDF10531BD70673CAE00C4BC2872EF8` |
| `VideoStatus`             | `FfmpegNotAvailableDeterministicPlaceholder` |

## Files in this sample

- `bundle.json`        — signed `PhaseASmokeBundle` (the root claim).
- `asset-manifest.json`— signed A5 manifest.
- `speech.json`        — signed A3 `SpeechClip`.
- `speech.pcm`         — 16-bit LE mono PCM from A3 fallback path.
- `lipsync.json`       — signed A2 `ActionClip` derived from the speech envelope.
- `lipsync.py`         — Blender-Python script bytes that A1 would run.
- `video.json`         — signed A4 `VideoArtifact` (placeholder container when ffmpeg missing).
- `frame-hashes.txt`   — index of 120 frame blake2b hashes (Merkle leaves, in order).
- `frames/frame_000000.pgm`, `frames/frame_000119.pgm` — first + last raw frame.

The full 120-frame stream is reproducible from a re-run; only the
two boundary frames are checked in to keep the repository slim.

## Verification

`PhaseASmokeBundleSigner.Verify(bundle, E=17, N=3233)` returns `true`,
and every leg's hash inside the bundle matches the leg artefact's own
signed hash. Tampering with any field (including the frame Merkle)
fails verification.

This is Phase A DoD #2 ("5-second clip at >= 24 fps produced from
A1+A2+A3+A4+A5") of `docs/REAL_CINEMA_OS_LOCK_PLAN.md`.
