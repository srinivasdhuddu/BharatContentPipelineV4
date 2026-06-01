# KRISHNA IDENTITY RIG RUNBOOK
# (P1.13 — Prelaunch Phase 1)
# Reason-trace Ns: `cinema.prelaunch.krishna-identity`
# Receipt schema:  `cinema.krishna-identity.manifest.v1`

This runbook is the operator-side companion to
[`src/SharedLibrary/Identity/KrishnaIdentityRig.cs`](../../src/SharedLibrary/Identity/KrishnaIdentityRig.cs)
and
[`src/SharedLibrary/Receipts/KrishnaIdentityManifestReceipt.cs`](../../src/SharedLibrary/Receipts/KrishnaIdentityManifestReceipt.cs).
It pins the **Krishna identity rig** (primary FirstMovie hero
character) and the **3-character reference-face roster** used by
`FirstMovieKeyframeService` (KAN-23) for IPAdapter-FaceID-based
identity-locked keyframe synthesis.

---

## §1. Identity capability matrix (locked)

| Axis | Value | Source |
|---|---|---|
| `BlendPath` | `assets/rigs/krishna/v1/rig.blend` | `PRELAUNCH_LOCK_PLAN` |
| `CharacterId` | `krishna` | `PRELAUNCH_LOCK_PLAN` |
| `FaceIdMode` | `IPAdapter-FaceID PLUS V2` | `FirstMovieKeyframeService` |
| `IPAdapterModel` | `ip-adapter-faceid-plusv2_sd15.bin` | `FirstMovieKeyframeService` |
| `IdentityLockMode` | `IPAdapter-FaceID+prompt+optional-LoRA` | `PRELAUNCH_LOCK_PLAN` |
| `LoraFileName` | `indian_painterly_v1.safetensors` | `FirstMovieReferenceFaces` |
| `LoraStrength` | `0.55` | `FirstMovieReferenceFaces` |
| `PromptOpening` | `young Lord Krishna, soft cobalt-blue skin,` | `FirstMovieReferenceFaces` |
| `PromptSignature` | `peacock feather` | `FirstMovieReferenceFaces` |
| `RefFace.arjuna` | `arjuna.png\|indian_painterly_v1.safetensors\|0.55` | `FirstMovieReferenceFaces` |
| `RefFace.krishna` | `krishna.png\|indian_painterly_v1.safetensors\|0.55` | `FirstMovieReferenceFaces` |
| `RefFace.narrator` | `narrator.png\|<none>\|0.00` | `FirstMovieReferenceFaces` |
| `ReferenceFacesRoot` | `/app/media/firstmovie/refs` | `FirstMovieReferenceFacesOptions` |
| `ReferenceFileName` | `krishna.png` | `FirstMovieReferenceFaces` |
| `RigRoot` | `assets/rigs` | `PRELAUNCH_LOCK_PLAN` |

15 axes, sorted Ordinal. Any drift in
`src/AssetFactoryService/Services/FirstMovie/FirstMovieReferenceFaces.cs`
or in this runbook is caught by the P1.13 lint suite.

---

## §2. Host prerequisites

1. Reference-face PNGs published under
   `${FirstMovie:Refs:Root}` (default `/app/media/firstmovie/refs`):
   - `krishna.png` — head-and-shoulders portrait, cobalt-blue skin
     tone preserved; 1024×1024 minimum; sRGB.
   - `arjuna.png` — head-and-shoulders portrait, athletic young
     warrior; 1024×1024 minimum; sRGB.
   - `narrator.png` — head-and-shoulders portrait, mature Indian
     female storyteller; 1024×1024 minimum; sRGB.
2. ComfyUI custom node `comfyui_ipadapter_plus` installed, with
   `ip-adapter-faceid-plusv2_sd15.bin` placed in
   `models/ipadapter/`.
3. (Optional) Indian-painterly LoRA `indian_painterly_v1.safetensors`
   placed in `models/loras/`. Absence is tolerated by
   `FirstMovieKeyframeService` (falls back to prompt descriptor +
   IPAdapter-FaceID alone).
4. (Future) Physical Blender rig at
   `assets/rigs/krishna/v1/rig.blend` for 3D output formats —
   see Honest Deferrals §6.

---

## §3. Identity-lock pipeline (KAN-23 wiring)

`FirstMovieKeyframeService` does, per keyframe:

1. Resolve `FirstMovieReferenceFaces.TryGet(characterId)` → entry.
2. If `${FirstMovie:Refs:Root}/<refFileName>` exists, upload it to
   ComfyUI and enable IPAdapter-FaceID PLUS V2 conditioning.
3. Use the locked `PromptDescriptor` text as the positive prompt
   prefix. (For Krishna: `young Lord Krishna, soft cobalt-blue
   skin, peacock feather in dark curly hair, ...`.)
4. If `<loraFileName>` is present in ComfyUI's LoRA directory, apply
   it at `LoraStrength` (0.55 for Krishna/Arjuna, 0.00 / disabled
   for narrator).
5. Output keyframe is signed via the FirstMovie keyframe receipt
   and links back to the Krishna identity manifest by axis hash.

---

## §4. Smoke probes

```bash
# 1. Reference face mounted?
docker exec bharat_assetfactory ls -1 /app/media/firstmovie/refs

# 2. IPAdapter-FaceID model present in ComfyUI?
docker exec bharat_comfy ls models/ipadapter | grep faceid

# 3. Optional LoRA present?
docker exec bharat_comfy ls models/loras | grep indian_painterly

# 4. Health probe (AssetFactoryService surfaces identity capability)
curl -fsS http://localhost:5021/health
```

---

## §5. Charter wiring

- Primitive: `SharedLibrary.Identity.KrishnaIdentityRig`
  (Ns `cinema.prelaunch.krishna-identity`).
- Signed receipt:
  `SharedLibrary.Receipts.KrishnaIdentityManifestReceipt`
  (schema `cinema.krishna-identity.manifest.v1`).
- Charter triple D=2753 / E=17 / N=3233 used for fixture sign +
  verify.
- Lint suite:
  `tests/IntegrationTests/KrishnaIdentity/KrishnaIdentityRigTests.cs`
  cross-asserts byte-equivalence between this primitive and
  `src/AssetFactoryService/Services/FirstMovie/FirstMovieReferenceFaces.cs`.

---

## §6. Honest Deferrals (Vow-12)

1. **Physical Krishna rig file.** `assets/rigs/krishna/v1/rig.blend`
   does NOT exist in this repository (greenfield gap as flagged in
   the P1.13 audit). The path is pinned in the manifest so operator
   tooling knows where to mount the file once produced. Producing
   the actual rigged Blender file is OUT OF SCOPE for P1.13.
2. **Reference-face PNGs.** `krishna.png` / `arjuna.png` /
   `narrator.png` are NOT in the repository — they are operator-
   supplied assets (likeness, consent, sourcing handled in P1.14
   Legal/consent review). Absence is tolerated at runtime: the
   keyframe service falls back to prompt-only conditioning.
3. **Indian-painterly LoRA.** `indian_painterly_v1.safetensors` is
   NOT shipped — it is fetched lazily into `models/loras/` on first
   use. Absence is tolerated.
4. **Identity drift telemetry.** `CharacterIdentityRegistry`
   (`src/SharedLibrary/Cinematic3D/CharacterIdentityRegistry.cs`)
   covers the cognitive-side identity-drift score for the
   4-archetype × 3-outfit pack. That is the INNOVATION-LOCK Phase
   5.1 surface; FirstMovie Krishna/Arjuna/Narrator are
   reference-face-identified (not archetype-identified) and use
   IPAdapter-FaceID + prompt for identity persistence. The two
   layers are deliberately distinct.
5. **3D output formats (F1, F13, F18, F20).** End-to-end Krishna
   rig render through Blender 5.1 + EEVEE-Next requires the
   deferred `.blend` file (item 1). Until then F1 hero output uses
   2D IPAdapter-FaceID identity-locked keyframes only.

---

## §7. Phase trigger

ACK is gated on brother's verbatim phrase:

> `brother lock p1.13 krishna rig done`
