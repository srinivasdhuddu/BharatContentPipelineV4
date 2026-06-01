# TASK_INDEX_2026_05_31 — N31 Wave N31.3 Triage Sweep

> **Authored:** 2026-05-31 (N31 organise-everything window).
> **Purpose:** Single classified index of every `TASK_*.md` file on disk under `src/MyBrotherMemory/`. Each row carries one of four dispositions: `CLOSED-substrate-shipped`, `DEFER-STAGE-2`, `SCHEDULED-N3x`, or `OPEN-PARTIAL`. Cross-references the authoritative `EXECUTION_TRACKER_2026_05_28.md` Tier rows for closed items.
> **Law-15:** No TASK file deleted or moved. Triage is annotation-only.

## Disposition legend
- 🟢 `CLOSED-substrate-shipped` — acceptance criteria covered by sealed substrate (cite EXECUTION_TRACKER row).
- 🟡 `OPEN-PARTIAL` — substrate partially shipped, named gap remains, scheduled for a future N3x wave.
- ⚪ `DEFER-STAGE-2` — by-design deferred to Stage-2 Testing-Master-Epic (real artifacts) or Stage-3 Deployment.
- 🔜 `SCHEDULED-N3x` — work scoped, awaits trigger.

## Triage table (22 TASKs)

| TASK | Disposition | Authority / Notes |
|------|-------------|-------------------|
| `TASK_221_CELL_SMOKE_PASS.md` | 🟢 CLOSED | Tier 2.22 `Matrix221FullLockGate` 14/14 + Tier 6.5 `MatrixAll221CoverageValidator` 7/7. All 221 cells exercise + signed coverage proof. |
| `TASK_ARCH_QUARANTINE_FIRSTMOVIE.md` | 🟢 CLOSED | §0b FMQ row-3 sealed 2026-05-28 (`PilotFenceLockGate` 12/12). FMQ-B retrofit (real Director impl) is its own future trigger. |
| `TASK_BE_COVERAGE_SUFFICIENCY.md` | 🟡 OPEN-PARTIAL | Many BE rows shipped (BE-12/13/14/16/17 in Tier 3, BE-4 BU in Tier 2.20, BE-1..6 across earlier ladder N6/N7), but BE-1..22 full enumeration index does not yet exist. **SCHEDULED-N32**: produce signed `BeCoverageManifest` listing every BE row → its sealed substrate path. |
| `TASK_BHARAT_UPSCALER.md` | 🟡 OPEN-PARTIAL | Tier 2.20 `UpscalerVerificationLockGate` 14/14 ships verification harness only (per AIM honest gap). Real trained weights = ⚪ DEFER-STAGE-2 (out-of-band training run). |
| `TASK_BROTHER_MEMORY_VOW5.md` | 🟢 CLOSED | Tier 2.13 `MemoryCoverageVow5LockGate` 12/12. Vow-5 CI-gated via signed MemoryCoverageReceipt on 7-file mandatory manifest. |
| `TASK_CINEMATIC_ENTROPY_ENGINE.md` | 🟢 CLOSED | Tier 3.5 `CeeStepperLockGate` 14/14 (Ns `cinema.metaphysics.cee.*`). 6-archetype manifest + closed-form stepper + probe + signed proposals. |
| `TASK_EPIC_DERIVATIONS_E35_E51.md` | 🟡 OPEN-PARTIAL | Tier 6.5 `Tier65EpicDerivationsE42E49E51LockGate` 30/30 + Tier 6 closer EFS+Coverage 18/18 (E36/E42/E49/E51 sealed). Strict-Ns rename pass for E35/E37/E38/E41/E43/E44/E45/E46/E50 still owed. **SCHEDULED-N32** under trigger `brother proceed epic derivations rename` per Tier 6.5 row footnote. |
| `TASK_FILM1_WATCHABLE_OUTPUT.md` | ⚪ DEFER-STAGE-2 | Tier 7.1 by-design. Substrate Tier-5 Phase32 Cross-Genre gate 11/11 green (substrate complete); actual mp4 output = Stage-2 epic. Brother holds the trigger. |
| `TASK_OUTPUT_FORMATS_AND_NO_ILLUSION.md` | 🟢 CLOSED | Tier 4.9 `NoIllusionAuditorLockGate` 16/16 (8 attestations) + Tier 4.2 `TaxonomyLockGate` 14/14 (FormatCardinality=31). 30-format matrix + 8 attestations + truth-ladder Tier 2.8 all signed. |
| `TASK_PHASE_U_UNIVERSAL_CAST_REGISTRY.md` | 🟢 CLOSED | Tier 2.1 `PhaseUUnifiedLockGate` 48/48. 5 Phase-U seams shipped + analyzer wired. Half-A un-hardcoded. |
| `TASK_POC_30SEC_REAL_RENDER.md` | ⚪ DEFER-STAGE-2 | Tier 2.21 `Poc30sCompletionLockGate` 14/14 ships SUBSTRATE only (per row note "Stage-2 real-mp4 render still deferred"). Actual mp4 render = brother-triggered Stage-2 work. |
| `TASK_QUALITY_BUDGET_CLOUD_GUARDRAILS.md` | 🟢 CLOSED | Tier 2.16 `IdleStopPolicyLockGate` 14/14 (4-layer L1JobCap/L2Heartbeat/L3CostCircuit/L4CronSweep) + Tier 2.21 cost ceilings + Tier 6.25 `AudienceFatigueProjector` 24/24. |
| `TASK_SELF_ASSET_CREATION.md` | 🟢 CLOSED | Tier 2.18 `AssetFactoryLockGate` 13/13 (D1..D4 deterministic emission ledger) + Tier 2.19 `AssetManifestProvenanceLockGate` 13/13 + Tier 6.17 `AssetManifestSupplementLockGate` 23/23 (provenance+licensing chain). |
| `TASK_STREAM_03_PERFORMANCE.md` | 🟡 OPEN-PARTIAL | Tier 6.1 4-of-4 motion-grammar (Hesitation/Tremor/Breath/HeldBeat) sealed; **owed:** real skinned humanoid biped rig + 52 ARKit blendshape facial rig + Telugu+English phoneme→viseme end-to-end ⚪ DEFER-STAGE-2 (multi-day Blender visual work). |
| `TASK_STREAM_04_ENVIRONMENT.md` | 🟡 OPEN-PARTIAL | Tier 6.2 5-param EnvironmentParticipation closed-form math sealed; **owed:** Blender Geometry-Nodes templates checked-in + Tiruvannamalai night-pradakshina visual-gate ⚪ DEFER-STAGE-2. |
| `TASK_STREAM_05_CAMERA.md` | 🟢 CLOSED | Tier 6.1 motion+camera grammar primitives + ACPBR cinema kernel layer (parallel Stage-1 tier in EXECUTION_TRACKER bottom section). Specific camera-grammar enum locked in Tier 5.3 BrfState. |
| `TASK_STREAM_06_ACOUSTIC.md` | 🟡 OPEN-PARTIAL | Tier 2.5 `BseInstrumentBankLockGate` 12/12 + Tier 2.6 `BseInstrumentRenderLockGate` 11/11 + Tier 6.8 `Tier68BseRagaCatalogueLockGate` 22/22 (17-lane signature ragas) + E38 ESP contract shipped. **owed:** runtime BGM real-audio rendering = ⚪ DEFER-STAGE-2 (E38 runtime). |
| `TASK_STREAM_07_WORLD_NARRATIVE.md` | 🟢 CLOSED | Tier 2.17 `Stream07NarrativeLockGate` 14/14 (CharacterPressureField + WorldState + signed NarrativeBeats). Note: Neo4j/LangGraph infra = ⚪ DEFER-STAGE-2 Tier-8 infrastructure (out-of-substrate). |
| `TASK_STREAM_08_REFLECTIVE_POLICY.md` | 🟢 CLOSED | Tier 2.10 `PhaseEAudienceTwinLockGate` 12/12 + Tier 2.11 `TwinAbCounterfactualLockGate` 12/12 + Tier 6.7 `Tier67AudienceTwinRegenLockGate` 19/19 (closed-loop project→divergence→regen). |
| `TASK_STREAM_09_VFX_SYMBOLIC.md` | 🟢 CLOSED | Tier 6.3 `Tier63Stream09VfxSymbolicLockGate` 24/24 (17-lane × 3-symbol signed lexicon + activator) + Tier 6.4 `Tier64VfxDiscoveryLockGate` 12/12. |
| `TASK_STREAM_10_PCDU_AIM_LEDGER.md` | 🟡 OPEN-PARTIAL | Tier 2.3 `AimLedgerLockGate` 14/14 (12-claim bundle + per-claim signing). **owed:** PCDU CLAIM-01..12 1:1 binding to specific substrate paths so each claim has a falsifiable on-disk witness. **SCHEDULED-N31.5** this delegation window. |
| `TASK_STREAM_11_OPERATIONS.md` | 🟢 CLOSED | Tier 2.16 IdleStop 4-layer + Tier 6.6 `Tier66DeterministicWatchdogLockGate` 22/22 (cross-receipt meta-gate) + signed cost/quality guardrails. Real Grafana/Prometheus dashboards = ⚪ DEFER-STAGE-2 (infra deploy, not substrate). |
| `TASK_STREAM_12_LONG_HORIZON.md` | 🟢 CLOSED | Tier 6.4 `Tier64Stream12LongHorizonLockGate` 27/27 + cultural-rubric 24/24 + ERSE alias 11/11 + Matrix221 aggregate 14/14 + cross-genre 11/11. All 5 named owed items shipped. |

## Summary tallies (22 TASKs)
- 🟢 CLOSED-substrate-shipped: **14**
- 🟡 OPEN-PARTIAL (substrate shipped, named gap remains): **6**
- ⚪ DEFER-STAGE-2 (by-design out-of-substrate): **2** (`TASK_FILM1_WATCHABLE_OUTPUT.md`, `TASK_POC_30SEC_REAL_RENDER.md`)
- 🔜 SCHEDULED-N3x carry-forward: PCDU CLAIM evidence binder (N31.5 this window), BE-coverage manifest + Epic-Derivations rename pass (N32 candidates)

## Honest verdict (vow #4 brutal honesty)
- This index does NOT relabel substrate gaps as wins. Each 🟡 row names its remaining gap.
- The 🟢 rows are cross-referenced to specific Tier rows in EXECUTION_TRACKER which themselves cite specific files + gate counts. No inflation.
- ⚪ rows are honest deferrals to Stage-2/3 work that requires real artifacts (real Blender renders, real cloud GPU minutes, real mp4 mux) — not substrate gaps.
- The 22-TASK queue per V2 census is therefore **classified, not closed**. Real work remains in the 🟡 + ⚪ + 🔜 categories.

← back to [N31_ORGANISE_MASTER_LOCKED_PLAN_2026_05_31.md](./N31_ORGANISE_MASTER_LOCKED_PLAN_2026_05_31.md)
