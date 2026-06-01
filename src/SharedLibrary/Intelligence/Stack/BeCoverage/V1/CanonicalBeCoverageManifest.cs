// Bharat Cinema OS · Canonical BE-1..BE-22 coverage manifest.
//
// Single source of truth: the 22 Bharat-Engine rows from
// BharatCinemaOSAIM/06_TECH_STACK.md §9 + 10/20/21. Each row binds:
//
//   (be_id, name, layer)
//   -> owning task file (repo-relative; either still under
//      src/MyBrotherMemory/ or moved to src/CompletedAlready/TasksUntillNow/)
//   -> ship-status enum (shipped | partially-shipped | locked | not-started | held)
//   -> primary tool string (which appears in the running stack)
//   -> owner service
//   -> honest gap (empty iff status == shipped).
//
// Status assignment is taken VERBATIM from
// src/MyBrotherMemory/TASK_BE_COVERAGE_SUFFICIENCY.md §2 matrix so the
// canonical receipt is reproducible from the brother-signed task spec.
// Re-status only via explicit substrate change (Law 18 honesty).
//
// Reason-trace Ns = "rcos.stack.be-coverage.manifest".

using System.Collections.Generic;
using System.Numerics;

namespace SharedLibrary.Intelligence.Stack.BeCoverage.V1;

public static class CanonicalBeCoverageManifest
{
    private const string CompletedPrefix = "src/CompletedAlready/TasksUntillNow/";
    private const string MemoryPrefix    = "src/MyBrotherMemory/";

    /// <summary>Mint the canonical signed 22-row manifest.</summary>
    public static BeCoverageManifest Mint(BigInteger d, BigInteger eExp, BigInteger n)
    {
        var rows = new List<BeRowBinding>(BeCoverageManifest.ExpectedRowCount);

        // ─── BE-1..7 + BE-10..11 substrate-truth refresh (2026-06-01 wave 16) ──
        // Prior canonical status (Locked) reflected the brother-spec snapshot
        // BEFORE the N-ladder substrate sealed for these rows. Substrate is
        // now ON DISK and signed under matching N-ladder LockGates (N1 Rarg,
        // N7 Waveguide, N9 KaranaVerb, N11 Bpf, N12 Ras, N13 Cas, N17 Bu, plus
        // Tier 2.7 KaranaCatalogue108, Tier 2.20 BuVerification, Tier 6.8
        // BseRagaCatalogue, Tier 6.16 CclComprehensionDigest). Stage-1
        // .NET substrate (planner / kernel / signer / catalogue) is sealed
        // per row; Stage-2 native bridges (CUDA, JUCE/SC chain, Blender DCC
        // wiring, trained-weights pipeline) remain owed. Honest status:
        // partially-shipped (Stage-1 sealed, Stage-2 named per row).
        // Non-additive: manifest hash rolls. Disclosed in commit msg.
        // Vow-4 brutal honesty: refused to leave Locked on rows with sealed
        // substrate on disk.

        rows.Add(BeCoverageSigner.MintRow(
            beId: 1,
            name: "Resolution-Adaptive Render Graph (RARG)",
            layer: "L1 — Film#1 substrate",
            owningTaskRelativePath: CompletedPrefix + "TASK_RESOLUTION_ADAPTIVE_RENDER_GRAPH.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: "Render.V1.Rarg (RarGraphCompiler + RarFilmBundleSigner + RarFinalizer + RarMasterSigner, 9-file scene-to-master chain)",
            ownerService: "OrchestratorService",
            honestGap: "N2 RargLockGate sealed; Stage-2 Blender per-tier emit + native EXR bridge owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 2,
            name: "Bharat Pixel Format (BPF)",
            layer: "L1",
            owningTaskRelativePath: CompletedPrefix + "TASK_BHARAT_PIXEL_FORMAT.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: "Bpf.V1.Container (.NET BpfGate/Reader/Writer/TileGrid + signed bundle hash)",
            ownerService: "RenderService",
            honestGap: "N11 BpfLockGate sealed (signed reason-trace tile + provenance claim); Stage-2 native linear-EXR emit by Blender owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 3,
            name: "Rasa-Aware Sampler (RAS)",
            layer: "L1",
            owningTaskRelativePath: CompletedPrefix + "TASK_RASA_AWARE_SAMPLER.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: "Ras.V1.Sampler.RasSamplePlanner (.NET pure-static plan + dispatch manifest + refusal record)",
            ownerService: "RenderService",
            honestGap: "N12 RasLockGate sealed (deterministic planner + attention map); Stage-2 CUDA sampler-bias kernel + Cycles bridge owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 4,
            name: "Bharat Upscaler (BU)",
            layer: "L1",
            owningTaskRelativePath: MemoryPrefix + "TASK_BHARAT_UPSCALER.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: "Bu.V1.Upscaler.BuUpscaler + Bu.V1.Verification.UpscalerVerificationSigner (.NET inference host scaffold + 5-floor verification harness)",
            ownerService: "UpscalerService",
            honestGap: "N17 BuLockGate + Tier 2.20 UpscalerVerificationLockGate sealed; Stage-2 trained IP-clean weights training pipeline owed (Topaz retired per Law 6)",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 5,
            name: "Bharat Acoustic Lattice (BAL)",
            layer: "L1",
            owningTaskRelativePath: CompletedPrefix + "TASK_BHARAT_ACOUSTIC_LATTICE.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: "Bal.V1.Lattice.BalSolver (.NET FDTD scaffold + signed geometry/grid/source/field-bundle)",
            ownerService: "AcousticService",
            honestGap: "N8 BalLatticeLockGate sealed (.NET FDTD substrate, 7-file lattice signed); Stage-2 Python/CUDA accelerator + JUCE/FluidSynth bridges owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 6,
            name: "Karana Verb Library (KVL — 108 verbs)",
            layer: "L1",
            owningTaskRelativePath: CompletedPrefix + "TASK_KARANA_VERB_LIBRARY.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: "Kvl.V1.Library.KaranaVerbBaker + KaranaVerbCatalogue (108-entry locked manifest, baker, pose-track bundle, Tier 2.7 catalogue gate)",
            ownerService: "PerformanceService",
            honestGap: "N9 KaranaVerbLockGate + Tier 2.7 KaranaCatalogue108LockGate (10/10) sealed (8 rasa-aligned implemented + 100 reserved-stubs); Stage-2 Blender Action Slot authored pose blends for the 100 reserved verbs owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 7,
            name: "Cultural Asset Substitution (CAS)",
            layer: "L1",
            owningTaskRelativePath: CompletedPrefix + "TASK_BHARAT_ENGINE_BE7_BE8.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: "Cas.V1.Shader.CasShaderEvaluator (.NET nativity-lane material substitution + cultural anisotropy term)",
            ownerService: "AssetIntelligenceService",
            honestGap: "N13 CasLockGate sealed (signed shader evaluator + 17-lane nativity); Stage-2 Blender per-lane material-slot binding owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 8,
            name: "Tile Render Graph (TRG)",
            layer: "L1",
            owningTaskRelativePath: CompletedPrefix + "TASK_BHARAT_ENGINE_BE7_BE8.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: "Trg.V1.Graph (TrgGate composition-violation audit + TrgCompositionMerkle + TileInputBundle + TrgTileCache + TrgTileSlice + TrgScheduler + TrgRefusalRecord, 7-file tile-render-graph substrate)",
            ownerService: "RenderService",
            honestGap: "N14 TrgLockGate sealed (12 facts under RUN_N14_LOCK); Stage-2 cross-job render-graph cache reuse policy + Blender tile-emit bridge owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 9,
            name: "Determinism Watchdog (DW)",
            layer: "L1",
            owningTaskRelativePath: CompletedPrefix + "TASK_DETERMINISM_WATCHDOG.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: "Watchdog.V1.DeterministicWatchdog (cross-receipt meta-gate: sorted-Ns merkle + RSA-signed proof bound to JobId+KernelTraceId+Seed; detects tampered/missing/added receipts across the set)",
            ownerService: "OrchestratorService",
            honestGap: "Tier 6.6 DeterministicWatchdog sealed (22/22 under RUN_TIER6_6_DETERMINISTIC_WATCHDOG_LOCK); Stage-2 auto-replay rerunner (deterministic re-execute on tamper-detect) owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 10,
            name: "Bharat Score Engine (BSE)",
            layer: "L1",
            owningTaskRelativePath: CompletedPrefix + "TASK_BHARAT_SCORE_ENGINE.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: "Bse.V1.Raga.RagaCatalogueSigner (17-lane signature-raga catalogue, signed) + Bse.V1.Bank/InstrumentRender (Tier 2.5+2.6)",
            ownerService: "BgmService",
            honestGap: "Tier 2.5 BseInstrumentBank + Tier 2.6 BseInstrumentRender + Tier 6.8 BseRagaCatalogue (22/22) sealed; Stage-2 JUCE/SC/Faust/STK/FluidSynth waveguide chain runtime assembly + real-audio BGM render owed (third-party cloud audio-gen retired per Law 6)",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 11,
            name: "Cinematic Comprehension Layer (CCL)",
            layer: "L1",
            owningTaskRelativePath: CompletedPrefix + "TASK_CINEMATIC_COMPREHENSION_LAYER.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: "Ccl.V1.Comprehension.CinematicComprehensionDigestSigner (.NET self-audit digest + histograms) + Ccl.V1.Verifier (felt-fidelity bp)",
            ownerService: "ComprehensionService",
            honestGap: "N16 CclLockGate + Tier 2.14 CclFeltFidelityLockGate + Tier 6.16 CclComprehensionDigest (22/22) sealed; Stage-2 native BPF tile reader + 7th Beauty-Fidelity axis runtime composition owed (Depth Anything informational only)",
            d, eExp, n));

        // ─── BE-12..22 substrate-truth refresh (2026-06-01) ─────
        // Prior canonical status (NotStarted / Held) reflected the
        // brother-spec snapshot BEFORE Tier 3.1..3.6 and Tier 5.3..5.7
        // sealed. Substrate is now ON DISK and signed under matching
        // *LockGate.cs classes. Honest re-status to partially-shipped
        // (Stage-1 substrate sealed; Stage-2 real-runtime / real-render
        // gates remain owed and named per-row in honestGap).
        // Non-additive: manifest hash rolls. Disclosed in commit msg.

        rows.Add(BeCoverageSigner.MintRow(
            beId: 12,
            name: "Emotional Continuum Physics Engine (ECPE)",
            layer: "L4 — Computational Metaphysics (Phase 19)",
            owningTaskRelativePath: CompletedPrefix + "TASK_EMOTIONAL_CONTINUUM_PHYSICS_ENGINE.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: ".NET pure-static kernel (Ecpe/V1/EcpePropagator)",
            ownerService: "MetaphysicsService",
            honestGap: "Stage-1 propagator sealed (Tier 3.2 EcpePropagatorLockGate 13/13); Stage-2 per-frame runtime wiring owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 13,
            name: "Mythic Symbol Engine (MSE)",
            layer: "L4 (Phase 20)",
            owningTaskRelativePath: CompletedPrefix + "TASK_MYTHIC_SYMBOL_ENGINE.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: ".NET pure-static (Mse/V1/MseEvaluator) + 16-symbol manifest signer",
            ownerService: "MetaphysicsService",
            honestGap: "Stage-1 evaluator + signed 16-symbol manifest sealed (Tier 3.3 MseEvaluatorLockGate 14/14); brother-signed symbol-operators.json fixture owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 14,
            name: "Cinematic Entropy Engine (CEE) + compile-time Audience Twin",
            layer: "L4 (Phase 21)",
            owningTaskRelativePath: CompletedPrefix + "TASK_CINEMATIC_ENTROPY_ENGINE.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: ".NET pure-static (Cee/V1/CeeStepper) + 6-archetype threshold manifest signer",
            ownerService: "MetaphysicsService",
            honestGap: "Stage-1 stepper + 6-archetype manifest sealed (Tier 3.5 CeeStepperLockGate 14/14); compile-time AudienceTwin wiring lives in Tier 2.10 PhaseE",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 15,
            name: "Temporal Subjectivity Runtime (TSR)",
            layer: "L4 (Phase 22)",
            owningTaskRelativePath: CompletedPrefix + "TASK_TEMPORAL_SUBJECTIVITY_RUNTIME.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: ".NET pure-static (Tsr/V1/TsrCompiler) + per-frame runtime application signer",
            ownerService: "MetaphysicsService",
            honestGap: "Stage-1 compiler + Stage-1 runtime sealed (Tier 3.6 TsrCompilerLockGate 14/14 + Tier 6.10 TsrRuntimeLockGate 16/16); render-pipeline frame-duration consumer wiring owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 16,
            name: "Memory Sedimentation Engine (MSEng)",
            layer: "L4 (Phase 23)",
            owningTaskRelativePath: CompletedPrefix + "TASK_MEMORY_SEDIMENTATION_ENGINE.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: ".NET pure-static (MemSed/V1/MemSedEngine) Sedimenter + Accessor closed-form laws",
            ownerService: "MetaphysicsService",
            honestGap: "Stage-1 sedimenter + accessor sealed (Tier 3.4 MemSedEngineLockGate 14/14); per-character anchor population in production loop owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 17,
            name: "LivedState Observer Core",
            layer: "L4 (Phase 24)",
            owningTaskRelativePath: CompletedPrefix + "TASK_LIVED_STATE_OBSERVER_CORE.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: ".NET LivedStateEvolutionEngine + ensemble aggregator (Observer/V1)",
            ownerService: "MetaphysicsService",
            honestGap: "Stage-1 single-observer step + multi-observer ensemble sealed (Tier 3.1 LivedStateObserverCoreLockGate 14/14 + Tier 6.9 EnsembleLockGate 22/22); observer-constitution.json brother-signed fixture owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 18,
            name: "BRF Core (BrfState + BrfKernel)",
            layer: "L4 — Chetana-Kshetra (Phase 27)",
            owningTaskRelativePath: CompletedPrefix + "TASK_BRF_PHASE27_BRF_STATE_KERNEL.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: ".NET pure-static (Brf/V1/BrfKernel) deriving 9-layer signed BrfState",
            ownerService: "ChetanaService",
            honestGap: "Stage-1 kernel + 9-layer state sealed (Tier 5.3 BrfPhase27BrfStateLockGate 16/16); production scene-graph consumer wiring owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 19,
            name: "Triple Projection (Mirror / Pressure / AudienceBody)",
            layer: "L4 (Phase 28)",
            owningTaskRelativePath: CompletedPrefix + "TASK_BRF_PHASE28_TRIPLE_PROJECTION.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: ".NET pure-static (Brf/V1/BrfProjector) Mirror/Antagonist/AudienceBody projections",
            ownerService: "ChetanaService",
            honestGap: "Stage-1 projector + 3 projection kinds sealed (Tier 5.4 BrfPhase28TripleProjectionLockGate 15/15); per-character per-shot projection-binding owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 20,
            name: "Liminal Activation Threshold",
            layer: "L4 (Phase 29)",
            owningTaskRelativePath: CompletedPrefix + "TASK_BRF_PHASE29_LIMINAL_ACTIVATION.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: ".NET pure-static (Brf/V1/BrfActivationKernel) + 12-genre liminal/archetypal threshold table",
            ownerService: "ChetanaService",
            honestGap: "Stage-1 kernel + 12-genre canonical threshold table sealed (Tier 5.5 BrfPhase29LiminalActivationLockGate 16/16); intensity-from-scene-tension upstream derivation owed",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 21,
            name: "Beauty Scalar (Beauty_frame = 4th-root(H_v*H_a*H_t*H_f))",
            layer: "L4 (Phase 30) — primary KPI",
            owningTaskRelativePath: CompletedPrefix + "TASK_BRF_PHASE30_BEAUTY_SCALAR.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: ".NET BeautyKernel pure-static, geometric-mean closed-form (Brf/V1/BeautyKernel)",
            ownerService: "ChetanaService",
            honestGap: "Stage-1 kernel + any-zero-harmonic-kills-beauty invariant sealed (Tier 5.6 BrfPhase30BeautyScalarLockGate 16/16, includes Film#1 30-frame-avg >= 0.65 falsifiable target); real Film#1 30-frame harmonics emission requires Stage-2 render run",
            d, eExp, n));

        rows.Add(BeCoverageSigner.MintRow(
            beId: 22,
            name: "Inter-Space Resonance + Geodesic Generator",
            layer: "L4 (Phase 31)",
            owningTaskRelativePath: CompletedPrefix + "TASK_BRF_PHASE31_INTERSPACE_RESONANCE.md",
            shipStatus: BeRowBinding.StatusPartiallyShipped,
            primaryTool: ".NET BrfResonanceLink + deterministic Dijkstra GeodesicGenerator (Brf/V1/Resonance*)",
            ownerService: "ChetanaService",
            honestGap: "Stage-1 link + deterministic geodesic sealed (Tier 5.7 BrfPhase31ResonanceLockGate 14/14); Phase 32 A/B blind-preference real-audience gate is Stage-2",
            d, eExp, n));

        return BeCoverageSigner.MintManifest(rows, d, eExp, n);
    }
}
