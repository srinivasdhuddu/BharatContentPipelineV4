// VL.cog.eta — Functional facts for EtaCalculator.
//
// Pins the architecture-review formula:
//     ETA = (missingAssets × avgTime) + queueWait + blenderTime + render
// plus the P50/P90 band, confidence score, hard-gate sentinel for Blocked
// jobs, and composition with EditBlastRadius (incremental render).

using FluentAssertions;
using SharedLibrary.Contracts.VideoLab.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class EtaCalculatorTests
{
    private static AssetReuseVerdict Reuse(string slot) =>
        new(new AssetRequirement(slot, "background"), AssetReuseDecision.Reuse,
            new AssetCandidate("a", 0.95, 0.90, IsLibraryFallback: false), 0.925, "reuse");
    private static AssetReuseVerdict SoftReuse(string slot) =>
        new(new AssetRequirement(slot, "background"), AssetReuseDecision.SoftReuse,
            new AssetCandidate("a", 0.85, 0.85, IsLibraryFallback: false), 0.85, "soft");
    private static AssetReuseVerdict Regen(string slot) =>
        new(new AssetRequirement(slot, "background"), AssetReuseDecision.Regenerate, null, 0, "regen");
    private static AssetReuseVerdict Blocked(string slot) =>
        new(new AssetRequirement(slot, "background", RegenerationAttempts: 3, MaxRegenerationAttempts: 3),
            AssetReuseDecision.Block, null, 0, "block");

    private static JobAssetReadiness ReadyOf(params AssetReuseVerdict[] verdicts) =>
        AssetReuseEngine.Rollup(verdicts);

    // ─── Hard-gate sentinel ──────────────────────────────────────────────

    [Fact]
    public void BlockedSlot_ReturnsNonRenderableSentinel_AndZeroCost()
    {
        var input = new JobEtaInput(ReadyOf(Reuse("s1"), Blocked("s2")));
        var eta = EtaCalculator.Estimate(input);

        eta.IsRenderable.Should().BeFalse();
        eta.P50Ms.Should().Be(JobEtaEstimate.NonRenderableSentinel);
        eta.P90Ms.Should().Be(JobEtaEstimate.NonRenderableSentinel);
        eta.Confidence.Should().Be(0);
        eta.Breakdown.Should().StartWith("BLOCKED");
    }

    [Fact]
    public void EmptyReadiness_NoSlotsPlanned_IsAlsoNonRenderable_DefensiveDefault()
    {
        // A job with zero asset requirements MUST NOT report a positive ETA —
        // the asset planner hasn't run yet. Lock the defensive default.
        var input = new JobEtaInput(AssetReuseEngine.Rollup(System.Array.Empty<AssetReuseVerdict>()));
        var eta = EtaCalculator.Estimate(input);

        eta.IsRenderable.Should().BeFalse();
        eta.P50Ms.Should().Be(JobEtaEstimate.NonRenderableSentinel);
    }

    // ─── Asset cost term ─────────────────────────────────────────────────

    [Fact]
    public void AssetCost_RegenerateCount_TimesMsPerAssetRegeneration()
    {
        // 3 regen slots × 30 000 ms = 90 000 ms.
        var input = new JobEtaInput(
            ReadyOf(Reuse("s1"), Regen("s2"), Regen("s3"), Regen("s4")),
            QueueDepth: 0, BlenderJobCount: 0,
            MsForFullRender: 0);                                       // isolate asset term

        var eta = EtaCalculator.Estimate(input);
        // RegenerateCount > 0 → IsReadyToRender=false → still renderable from
        // ETA's perspective? No — IsRenderable only checks BlockedCount, not
        // RegenerateCount, so the operator can see "if I let regen finish,
        // ETA = X". Locks that behavioural distinction.
        eta.IsRenderable.Should().BeTrue();
        eta.AssetCostMs.Should().Be(3 * 30_000);
    }

    [Fact]
    public void AssetCost_SoftReuseTier_CostsMicroAdjustNotFullRegen()
    {
        // Architecture review §"SoftReuseThreshold": soft tier << regen cost.
        // 2 soft × 4 000 = 8 000 ms vs 2 regen × 30 000 = 60 000 ms.
        var input = new JobEtaInput(
            ReadyOf(SoftReuse("s1"), SoftReuse("s2")),
            MsForFullRender: 0);

        var eta = EtaCalculator.Estimate(input);
        eta.AssetCostMs.Should().Be(2 * 4_000);
    }

    [Fact]
    public void AssetCost_ReuseAndFallback_ZeroCost_BecauseAssetIsAlreadyAvailable()
    {
        // Reuse + FallbackToLibrary contribute zero asset cost — the asset
        // already exists, no work to do.
        var fallback = new AssetReuseVerdict(
            new AssetRequirement("s2", "background"), AssetReuseDecision.FallbackToLibrary,
            new AssetCandidate("lib", 0.93, 0.90, IsLibraryFallback: true), 0.865, "fallback");

        var input = new JobEtaInput(ReadyOf(Reuse("s1"), fallback), MsForFullRender: 0);
        var eta = EtaCalculator.Estimate(input);

        eta.AssetCostMs.Should().Be(0);
    }

    // ─── Queue + Blender terms ───────────────────────────────────────────

    [Fact]
    public void QueueCost_DepthTimesMsPerSlot()
    {
        var input = new JobEtaInput(ReadyOf(Reuse("s1")),
            QueueDepth: 5, MsForFullRender: 0);
        var eta = EtaCalculator.Estimate(input);
        eta.QueueCostMs.Should().Be(5 * 6_000);
    }

    [Fact]
    public void BlenderCost_JobCountTimesMsPerBlenderJob()
    {
        var input = new JobEtaInput(ReadyOf(Reuse("s1")),
            BlenderJobCount: 2, MsForFullRender: 0);
        var eta = EtaCalculator.Estimate(input);
        eta.BlenderCostMs.Should().Be(2 * 90_000);
    }

    // ─── Render term composes with EditBlastRadius ──────────────────────

    [Fact]
    public void RenderCost_NoBlastRadius_DefaultsToFullRenderBudget()
    {
        var input = new JobEtaInput(ReadyOf(Reuse("s1")), MsForFullRender: 25_000);
        var eta = EtaCalculator.Estimate(input);
        eta.RenderCostMs.Should().Be(25_000);
    }

    [Fact]
    public void RenderCost_NoOpBlastRadius_IsZero_AllowingShortCircuit()
    {
        // A blast radius with zero dirty segments means the operator's
        // pending edit is a no-op — the Orchestrator can skip the render
        // dispatch entirely. ETA must reflect that.
        var noopRadius = new EditBlastRadius(
            DirtySegmentCount: 0, TotalSegmentCount: 5,
            DirtySegmentIndices: System.Array.Empty<int>(),
            DirtySceneNumbers:   System.Array.Empty<int>(),
            AppliedChanges:      System.Array.Empty<EditChange>(),
            EstimatedExtraRenderMs: 0,
            FirstDirtyStartMs: 0, LastDirtyEndMs: 0,
            IsGlobalBlast: false);

        var input = new JobEtaInput(ReadyOf(Reuse("s1")),
            BlastRadius: noopRadius, MsForFullRender: 25_000);
        var eta = EtaCalculator.Estimate(input);

        eta.RenderCostMs.Should().Be(0);
    }

    [Fact]
    public void RenderCost_FromBlastRadius_UsesEstimatedExtraRenderMs_NotFullRender()
    {
        // Incremental render: 2 dirty segments × 5_000 ms each = 10_000 ms,
        // not the 25_000 full-render budget.
        var radius = new EditBlastRadius(
            DirtySegmentCount: 2, TotalSegmentCount: 10,
            DirtySegmentIndices: new[] { 1, 2 },
            DirtySceneNumbers:   new[] { 11, 12 },
            AppliedChanges:      System.Array.Empty<EditChange>(),
            EstimatedExtraRenderMs: 10_000,
            FirstDirtyStartMs: 1_000, LastDirtyEndMs: 3_000,
            IsGlobalBlast: false);

        var input = new JobEtaInput(ReadyOf(Reuse("s1")),
            BlastRadius: radius, MsForFullRender: 25_000);
        var eta = EtaCalculator.Estimate(input);

        eta.RenderCostMs.Should().Be(10_000);
    }

    // ─── P50 / P90 / Confidence ─────────────────────────────────────────

    [Fact]
    public void P50_IsExactSumOfCostTerms()
    {
        // Asset 30k + queue 12k + blender 90k + render 25k = 157 000 ms.
        var input = new JobEtaInput(
            ReadyOf(Reuse("s1"), Regen("s2")),
            QueueDepth: 2,
            BlenderJobCount: 1,
            MsForFullRender: 25_000);

        var eta = EtaCalculator.Estimate(input);
        eta.P50Ms.Should().Be(eta.AssetCostMs + eta.QueueCostMs + eta.BlenderCostMs + eta.RenderCostMs);
        eta.P50Ms.Should().Be(30_000 + 12_000 + 90_000 + 25_000);
    }

    [Fact]
    public void P90_IsAtLeast_P50_NeverLower()
    {
        // P90 = P50 × (1 + σ), σ ≥ 0 → P90 ≥ P50 always.
        var input = new JobEtaInput(
            ReadyOf(Reuse("s1"), Regen("s2")),
            QueueDepth: 2, BlenderJobCount: 1, MsForFullRender: 25_000);
        var eta = EtaCalculator.Estimate(input);
        eta.P90Ms.Should().BeGreaterThanOrEqualTo(eta.P50Ms);
    }

    [Fact]
    public void P90_GreaterThan_P50_WhenAnyVarianceTermIsNonZero()
    {
        // With regenerations + blender + queue all non-zero, σ > 0 strictly.
        var input = new JobEtaInput(
            ReadyOf(Reuse("s1"), Regen("s2")),
            QueueDepth: 1, BlenderJobCount: 1, MsForFullRender: 1_000);
        var eta = EtaCalculator.Estimate(input);
        eta.P90Ms.Should().BeGreaterThan(eta.P50Ms);
    }

    [Fact]
    public void Confidence_DropsAsRegenerationShareOfCostRises()
    {
        // Pure render (deterministic ffmpeg) → high confidence.
        var pureRender = new JobEtaInput(ReadyOf(Reuse("s1")),
            QueueDepth: 0, BlenderJobCount: 0, MsForFullRender: 25_000);

        // Same job but dominated by regenerations → lower confidence.
        var regenHeavy = new JobEtaInput(
            ReadyOf(Regen("s1"), Regen("s2"), Regen("s3"), Regen("s4")),
            QueueDepth: 0, BlenderJobCount: 0, MsForFullRender: 1_000);

        var c1 = EtaCalculator.Estimate(pureRender).Confidence;
        var c2 = EtaCalculator.Estimate(regenHeavy).Confidence;
        c2.Should().BeLessThan(c1);
        c1.Should().BeInRange(0.0, 1.0);
        c2.Should().BeInRange(0.0, 1.0);
    }

    // ─── Operator-facing breakdown string ───────────────────────────────

    [Fact]
    public void Breakdown_FormatsAsSecondsWithBandPercent_InvariantCulture()
    {
        // Locks the format string the Angular UI binds to. F1 seconds, F0
        // band percent, all InvariantCulture (no comma decimal separators).
        var input = new JobEtaInput(
            ReadyOf(Reuse("s1"), Regen("s2")),
            QueueDepth: 2, BlenderJobCount: 1, MsForFullRender: 25_000);
        var eta = EtaCalculator.Estimate(input);

        eta.Breakdown.Should().Match("*s assets + *s queue + *s blender + *s render = *s (±*%)");
        eta.Breakdown.Should().Contain("30.0 s assets");
        eta.Breakdown.Should().Contain("12.0 s queue");
        eta.Breakdown.Should().Contain("90.0 s blender");
        eta.Breakdown.Should().Contain("25.0 s render");
    }

    // ─── Custom budgets + determinism ───────────────────────────────────

    [Fact]
    public void CustomBudgets_AreHonoured_NotHardcoded()
    {
        // Faster machines / different codecs / experimental engines pass
        // their own per-resource budgets.
        var input = new JobEtaInput(
            ReadyOf(Reuse("s1"), Regen("s2")),
            QueueDepth: 2, BlenderJobCount: 1,
            MsPerAssetRegeneration: 10_000,
            MsPerQueueSlot:         3_000,
            MsPerBlenderJob:        45_000,
            MsForFullRender:        12_000);

        var eta = EtaCalculator.Estimate(input);
        eta.AssetCostMs.Should().Be(10_000);
        eta.QueueCostMs.Should().Be(6_000);
        eta.BlenderCostMs.Should().Be(45_000);
        eta.RenderCostMs.Should().Be(12_000);
    }

    [Fact]
    public void Determinism_RepeatedEstimateProducesIdenticalResult()
    {
        var input = new JobEtaInput(
            ReadyOf(Reuse("s1"), Regen("s2")),
            QueueDepth: 2, BlenderJobCount: 1, MsForFullRender: 25_000);

        var a = EtaCalculator.Estimate(input);
        var b = EtaCalculator.Estimate(input);

        b.P50Ms.Should().Be(a.P50Ms);
        b.P90Ms.Should().Be(a.P90Ms);
        b.Confidence.Should().Be(a.Confidence);
        b.Breakdown.Should().Be(a.Breakdown);
    }

    [Fact]
    public void Composition_FullScenario_ChainsAllFourCostTerms()
    {
        // End-to-end: 1 reuse + 1 soft + 2 regen, queue=3, blender=1,
        // partial render via blast radius. Locks that all four cost surfaces
        // contribute additively.
        var radius = new EditBlastRadius(
            DirtySegmentCount: 3, TotalSegmentCount: 10,
            DirtySegmentIndices: new[] { 1, 2, 3 },
            DirtySceneNumbers:   new[] { 11, 12, 13 },
            AppliedChanges:      System.Array.Empty<EditChange>(),
            EstimatedExtraRenderMs: 15_000,
            FirstDirtyStartMs: 1_000, LastDirtyEndMs: 4_000,
            IsGlobalBlast: false);

        var input = new JobEtaInput(
            Readiness:       ReadyOf(Reuse("s1"), SoftReuse("s2"), Regen("s3"), Regen("s4")),
            QueueDepth:      3,
            BlenderJobCount: 1,
            BlastRadius:     radius);

        var eta = EtaCalculator.Estimate(input);

        eta.AssetCostMs.Should().Be((2 * 30_000) + (1 * 4_000));   // 64 000
        eta.QueueCostMs.Should().Be(3 * 6_000);                     // 18 000
        eta.BlenderCostMs.Should().Be(1 * 90_000);                  // 90 000
        eta.RenderCostMs.Should().Be(15_000);                       // incremental, not full
        eta.P50Ms.Should().Be(64_000 + 18_000 + 90_000 + 15_000);   // 187 000
        eta.IsRenderable.Should().BeTrue();
    }
}
