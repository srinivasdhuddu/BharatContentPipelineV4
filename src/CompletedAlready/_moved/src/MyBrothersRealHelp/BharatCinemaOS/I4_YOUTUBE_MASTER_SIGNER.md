# I-4 — YouTube Master Signer  `[PROPOSED]`

> **One-line:** Every YouTube upload is preceded by a canonical hash + signed manifest, so we can prove which exact film we shipped.
> **Namespace:** `cinema.publish.youtube`
> **Status:** Paper-lock.

## Why
The day Film #1 goes viral, brother needs to prove **this exact bytes** is the master. Re-encodes, mirrors, takedown disputes — all need a signed receipt. Brother charter rule 9 (signed artefacts) demands it anyway.

## What — manifest shape
```text
YouTubeMasterManifest:
  film_id: f1-tnarc-2026
  title: "The Man Who Walked Through a Civilization — Tamil Nadu Arc"
  master_path: bharat_media/f1-tnarc-2026/master/youtube-1080p.mp4
  master_blake2b: <64-hex>
  duration_s: 1812.4
  resolution: 1920x1080
  fps: 24
  audio_codec: aac
  audio_lang_track: te-IN
  subtitle_tracks: [ te-IN, en-US, hi-IN ]
  bake_cache_root_hash: <64-hex>          # I-1 binding
  direction_plan_hash: <64-hex>
  voice_pick_log_hash: <64-hex>           # I-3 binding
  built_at_utc: 2026-MM-DDTHH:MM:SSZ
  builder_seed: <uint64>
  signature_rsa: <hex>                    // textbook RSA over canonical JSON
```

Stored at `bharat_media/<FilmId>/master/youtube-manifest.json` + `.sig`.

## Pipeline binding
1. After Topaz upscale completes → run signer.
2. Refuse upload if manifest fails to verify locally.
3. Reason on success: `cinema.publish.youtube|master-signed:<filmId>`.
4. Reason on tamper: `cinema.publish.youtube|master-tampered:<filmId>` + halt.

## Why textbook RSA
Mirrors existing `RecipeSigner` so signers are uniform across the codebase. Test triple `D=2753, E=17, N=3233` for fixtures. Production keys generated and stored in `infra/keys/` (out of git, brother-only access).

## Distribution-side hooks
- Manifest hash printed in YouTube description as `bake://<filmId>/<short-hash>` — auditable from outside.
- If brother re-uploads later (e.g. to fix a thumbnail), new manifest issued, old one rotated to `master/archive/`. Never deleted.

## Open
- Should we also publish manifest to a public IPFS pin / GitHub Pages for external verifiability?
- Is RSA-2048 enough or move to Ed25519 for new keys? (charter says textbook RSA — keep for now)

## Acceptance test (paper)
- Build master, sign, verify locally → pass.
- Flip 1 byte in master file → verify fails with `master-tampered`.
- Re-encode same render with different builder_seed → different manifest hash, both archived.
