# TASK_CHARACTERKIT_ASSEMBLY — Character Soul-Bundle Integration Pipeline

> **Closes AIM gap V4-G4.** Spec source: [`BharatCinemaOSAIM/13_INTERACTIVE_WORLDS_AND_CHARACTERS.md`](../../BharatCinemaOSAIM/13_INTERACTIVE_WORLDS_AND_CHARACTERS.md) §4.

## Why this exists

`CharacterKit` is defined in AIM 13 §4:

```csharp
public sealed record CharacterKit(
    CharacterId Id,
    RigHash RigHash,
    MeshHash MeshHash,
    BlendshapeSetHash BlendshapeSetHash,
    VoiceDnaHash VoiceDnaHash,
    IReadOnlyList<ActingVerbId> PermittedVerbs,
    IReadOnlyDictionary<NativityLane, CulturalOverlayHash> Overlays,
    Blake2bHash IdentityHash,        // bound across all nativities
    byte[] Signature                 // RSA
);
```

Components live in different tasks:

| Component | Producing task |
|---|---|
| `RigHash`, `BlendshapeSetHash` | [TASK_STREAM_03_PERFORMANCE.md](./TASK_STREAM_03_PERFORMANCE.md) |
| `MeshHash` | [TASK_CHILD_REPLACEMENT_INHOUSE_ASSETS.md](./TASK_CHILD_REPLACEMENT_INHOUSE_ASSETS.md) |
| `VoiceDnaHash` | [TASK_STREAM_06_ACOUSTIC.md](./TASK_STREAM_06_ACOUSTIC.md) |
| `Overlays` (per-nativity) | [TASK_TAXONOMY_9_DIALS.md](./TASK_TAXONOMY_9_DIALS.md) |
| `IdentityHash` | [TASK_SELF_ASSET_CREATION.md](./TASK_SELF_ASSET_CREATION.md) |

**No task owns the integrated assembly.** This task does.

## Scope

1. `CharacterKitAssembler` pure-static — collects all 7 hash components, sorts canonically, derives `IdentityHash = blake2b256(canonical_concat)`, RSA-signs.
2. `AssetFactoryService.AssembleCharacterKit(charId, nativitySet) → CharacterKit`. Idempotent.
3. PCDU integration: `CharacterKit.IdentityHash` becomes the `Character.NodeId` in the PCDU DAG (see [TASK_PCDU_12_CLAIMS_LEDGER.md](./TASK_PCDU_12_CLAIMS_LEDGER.md) claim #11).
4. Cross-nativity invariant: same character in T7 Telugu and T7 Hindi → same `IdentityHash`. The `Overlays` dict carries the per-nativity differences without breaking identity.

## Definition of Done

- `CharacterKit` record implemented exactly per AIM 13 §4 schema.
- `CharacterKitAssembler` ships with `Ns = "VL.character.kit";` reason-trace.
- Assembly is deterministic: same components → same `IdentityHash`.
- Signature round-trip: tamper any component → verification fails.
- PCDU lookup test: Krishna assembled with T7-Telugu overlay vs T7-Hindi overlay → both resolve to same PCDU `Character.NodeId`.

## Falsifying gates

- **G-CK1:** Deterministic assembly proven by 1000-iteration test.
- **G-CK2:** Tamper any component hash → signature verification fails.
- **G-CK3:** Cross-nativity identity proven for Krishna in 5+ nativity lanes.
- **G-CK4:** PCDU claim #11 ("cross-nativity character identity") falsifying gate from [`19_PCDU_AIM_LEDGER.md`](../../BharatCinemaOSAIM/19_PCDU_AIM_LEDGER.md) passes using this assembler.

## Dependencies

All 5 producing tasks listed above. Cannot ship until they ship.

## Phase

C-D (after [TASK_STREAM_03_PERFORMANCE.md](./TASK_STREAM_03_PERFORMANCE.md) and [TASK_STREAM_06_ACOUSTIC.md](./TASK_STREAM_06_ACOUSTIC.md) provide their hashes). Trigger phrase: `brother proceed character kit`.

## Honesty marker

Until shipped, PCDU claim #11 is unprovable. Status: **not started**.
