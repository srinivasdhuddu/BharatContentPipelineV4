# Phase A5 sample — locked seed asset library

Runs the locked seed asset library exactly per `docs/REAL_CINEMA_OS_LOCK_PLAN.md` Phase A5 DoD:
**1 character + 3 props + 3 environments**, each a signed `LibraryAsset` under
`cinema.rcos.runtime.asset.v1`, all bound together by a signed
`AssetLibraryManifest` (`cinema.rcos.runtime.asset.manifest.v1`) with a Blake2b Merkle root over the 7
asset hashes in declared order.

## Run

```
dotnet run --project tools/PhaseA5Sample/PhaseA5Sample.csproj -c Debug
```

Outputs to `samples/phase-a5/`:

| Path | What it is |
| --- | --- |
| `manifest.json` | Signed `AssetLibraryManifest`. |
| `payloads/*.bin` | One file per declared asset — text-tagged `BCP-ASSET-STUB` envelopes. |

## Frozen reference hashes (fixed UTC `2026-05-12T12:00:00Z`, charter triple D=2753 E=17 N=3233)

```
LIBRARY  id=bcp-seed-v1  version=1.0.0
LIBRARY  assetCount=7
LIBRARY  merkleRoot   = 7250BFF29789BD590D4EFBAE218CFD55C2B8EB9EC77DEE6C28CB2A1DADF45D03
LIBRARY  manifestHash = E041E208C856C08FB3DEEB287955ECBED4D10E08847F59DA28212D81AD700BA5

ASSET    char-protagonist  Character    1024 bytes  7348D1E9236CF7B899C4D679FD36410F040F0315EF3BD26095F12E96842D27A4
ASSET    prop-sword        Prop          512 bytes  F35DB8EFC1C2641E0CD2EA09E2E7032BEAA538287537E4C5F342249D3F8B169F
ASSET    prop-lamp         Prop          512 bytes  F1A9AE7E6EC46B0BA449D4BD7AD9C930A999D454A9842338B3471E4986B26E43
ASSET    prop-book         Prop          512 bytes  D6F524E6134945A6F8872F65B07AE3D093216CEB6C681194B66A8F65D790C935
ASSET    env-battlefield   Environment  2048 bytes  BA24BA378FE2D36D094DFFECE201D4AEA093BC7032DB2AAFDEB9A797505EDC94
ASSET    env-temple        Environment  2048 bytes  8F46C0B83C2CD8BEDADDF42A84ED6D344C98AA1AE0830CE0887956B4D295E2AE
ASSET    env-street        Environment  2048 bytes  325EAC834BFA61D61DBC59AD0A6F79743C31F4A6916510E6A53BB9BEF4209379
```

The sample also runs a **tamper probe**: it copies the on-disk `prop-sword.bin`, flips its first byte,
hands the corrupted payload to `AssetLoader.Load(...)`, and asserts the loader throws
`payload-hash-mismatch:prop-sword|...`. This satisfies DoD: **"loader rejects unsigned / tampered assets"**.

## Honest scope

Payloads on this dev host are deterministic `BCP-ASSET-STUB` text envelopes — sized differently per
`AssetKind` (1024 / 512 / 2048 bytes) so kinds are byte-distinguishable, but **not** real GLB / HDRI
data. The schema is unchanged when real assets are dropped in; only the `Format` tag flips from
`placeholder-glb-stub` / `placeholder-hdri-stub` to the real format. Loader semantics, signature contract,
Merkle root behaviour and tamper rejection all stay identical.

## Provenance fields (honesty)

Every `LibraryAsset` carries:

- `LicenseTag` — currently `bcp-internal`; flips to real licence id when external assets are ingested.
- `SourceUri` — currently `bcp://seed/v1/...` synthetic; flips to the real provenance URL.

These are inside the signature, so changing them after-the-fact breaks verify.
