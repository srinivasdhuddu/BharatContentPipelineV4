# Phase A4 sample — signed VideoArtifact (frames + speech → muxed mp4-or-placeholder)

This sample wires **Phase A3 (signed speech + raw PCM)** through to **Phase A4 (signed video container)** under
`REAL_CINEMA_OS_LOCK_PLAN.md`. It is reproducible on any host regardless of `ffmpeg` / `piper` availability —
both subsystems fall back to byte-deterministic tagged placeholders when their binaries are missing.

## Run

```
dotnet run --project tools/PhaseA4Sample/PhaseA4Sample.csproj -c Debug
```

Outputs to `samples/phase-a4/`:

| File | What it is |
| --- | --- |
| `speech.json` | Signed `SpeechClip` record (A3 contract). |
| `speech.pcm`  | Raw 16-bit LE mono PCM at `speech.SampleRateHz`. |
| `video.json`  | Signed `VideoArtifact` record (A4 contract). |
| `.work/`      | ffmpeg scratch dir (frame_*.png + audio.pcm + out.mp4 when real path runs). |

## Frozen reference output (no piper, ffmpeg present-but-fallback)

On this dev host: piper absent → deterministic-placeholder PCM (text-derived). ffmpeg 8.1 is on PATH,
but the sample's frames are 8-byte synthetic blobs (not valid PNGs) on purpose so the sample stays
reproducible without Blender — ffmpeg correctly rejects them and we fall back to the tagged
placeholder container. Status is honestly recorded.

```
SPEECH   status=PiperNotAvailableDeterministicPlaceholder
SPEECH   audioHash=2626B8B831137735866CFA5E6789D05B6A7A8AF17342AD9566E570CB317D1438
SPEECH   samples=119952  durationMs=5440
VIDEO    status=FfmpegNotAvailableDeterministicPlaceholder
VIDEO    ffmpeg=ffmpeg version 8.1-full_build-www.gyan.dev ... |ffmpeg-emitted-no-output
VIDEO    frames=24  fps=24  durationMs=1000
VIDEO    containerBytes=2001
VIDEO    containerHash=7E1F6B1975B1B08911AE2850DA220198EA560338F3E2D026C0DE6C1CE2011E83
VIDEO    audioHash=2626B8B831137735866CFA5E6789D05B6A7A8AF17342AD9566E570CB317D1438
VIDEO    artifactHash=AEC84CA71CE2BC0184C4A97BEE5CCF08A1499C5DE852F9355A183E8E91E154F0
```

Wire-through proof: `VIDEO.audioHash == SPEECH.audioHash` — the exact PCM bytes that A3 signed are the
exact PCM bytes A4 hashed into the video signature.

## Honest status field

`VideoArtifact.Status` is one of:

- `MuxedByRealFfmpeg` — ffmpeg ran, accepted the frames + PCM, produced a real MP4.
- `FfmpegNotAvailableDeterministicPlaceholder` — either ffmpeg is missing **or** ffmpeg ran but produced
  no output (e.g. rejected the inputs). Either way a tagged
  `BCP-PLACEHOLDER-MP4\n…` envelope is built deterministically from the inputs so the container hash is
  still meaningful and signed.

`FfmpegVersionLine` records what version (or `ffmpeg-not-available`) was actually consulted, with a
`|ffmpeg-emitted-no-output` suffix when ffmpeg was present but produced no output.

## Determinism contract

- All randomness via `SeedHashBlake2b = blake2b({Ns}:{jobId}|{clipId}|{fps}|{w}x{h}|{rate}|{frames}|{samples})`.
- Per-frame Blake2b-256 hashes recorded inside the signature → tampering with any frame breaks Verify.
- Canonical JSON (PascalCase, sorted, no whitespace, strict numbers, enum-as-string) → Blake2b → textbook
  RSA `(D=2753, E=17, N=3233)` via `RsaModularSign`. Fixed UTC `2026-05-12T12:00:00Z`.
