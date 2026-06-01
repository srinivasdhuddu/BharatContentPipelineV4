// VL.cog.lifecycle — Functional facts for JobLifecycleCoordinator.
//
// Locks the 9-stage state machine: each gate, blocked + failed terminals,
// monotonic progression, determinism, and the end-to-end fixed-point fold
// that drives a fully-evidenced job from Created to ExportReady in one call.

using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class JobLifecycleCoordinatorTests
{
    // ─── Helpers ─────────────────────────────────────────────────────────

    private static JobAssetReadiness ReadyOf(int reuse, int soft = 0, int fallback = 0,
                                             int regen = 0, int blocked = 0)
    {
        var verdicts = new System.Collections.Generic.List<AssetReuseVerdict>();
        var req = new AssetRequirement("s", "background");
        var cand = new AssetCandidate("a", 0.95, 0.90, false);
        for (int i = 0; i < reuse; i++)
            verdicts.Add(new AssetReuseVerdict(req, AssetReuseDecision.Reuse, cand, 0.925, "r"));
        for (int i = 0; i < soft; i++)
            verdicts.Add(new AssetReuseVerdict(req, AssetReuseDecision.SoftReuse, cand, 0.85, "s"));
        for (int i = 0; i < fallback; i++)
            verdicts.Add(new AssetReuseVerdict(req, AssetReuseDecision.FallbackToLibrary, cand, 0.86, "f"));
        for (int i = 0; i < regen; i++)
            verdicts.Add(new AssetReuseVerdict(req, AssetReuseDecision.Regenerate, null, 0, "rg"));
        for (int i = 0; i < blocked; i++)
            verdicts.Add(new AssetReuseVerdict(req, AssetReuseDecision.Block, null, 0, "b"));
        return AssetReuseEngine.Rollup(verdicts);
    }

    private static JobRenderModeProfile MockProfile(int sceneCount = 3, int blenderScenes = 0)
    {
        var decisions = new System.Collections.Generic.List<SceneRenderModeDecision>();
        for (int i = 0; i < blenderScenes; i++)
            decisions.Add(new SceneRenderModeDecision(i + 1, RenderMode.BlenderParametric, 0.80f, new[] { "x" }));
        for (int i = blenderScenes; i < sceneCount; i++)
            decisions.Add(new SceneRenderModeDecision(i + 1, RenderMode.Parallax2_5D, 0.80f, new[] { "x" }));
        return JobRenderModeProfiler.Build(new SceneRenderPlan(System.Guid.NewGuid(), decisions, System.DateTimeOffset.UtcNow));
    }

    private static JobEtaEstimate MockEta() =>
        EtaCalculator.Estimate(new JobEtaInput(ReadyOf(reuse: 1)));

    // ─── Per-stage gate facts ────────────────────────────────────────────

    [Fact]
    public void Gate_Created_WithoutScriptHash_Stays()
    {
        var t = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.Created,
            new JobLifecycleContext());

        t.Outcome.Should().Be(JobLifecycleOutcome.Stayed);
        t.From.Should().Be(JobLifecycleStage.Created);
        t.To.Should().Be(JobLifecycleStage.Created);
        t.Reason.Should().Contain("ScriptHash");
    }

    [Fact]
    public void Gate_Created_WithScriptHash_AdvancesToScriptLocked()
    {
        var t = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.Created,
            new JobLifecycleContext(ScriptHash: "abc123def456"));

        t.Outcome.Should().Be(JobLifecycleOutcome.Advanced);
        t.To.Should().Be(JobLifecycleStage.ScriptLocked);
        t.DidAdvance.Should().BeTrue();
    }

    [Fact]
    public void Gate_ScriptLocked_WithoutModeProfile_Stays()
    {
        var t = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.ScriptLocked,
            new JobLifecycleContext(ScriptHash: "h"));

        t.Outcome.Should().Be(JobLifecycleOutcome.Stayed);
        t.Reason.Should().Contain("RenderModeProfile").And.Contain("RenderModePlanner");
    }

    [Fact]
    public void Gate_ScriptLocked_WithEmptyProfile_Stays_DefensiveCheck()
    {
        // An empty plan must NOT count as Stage-2 evidence — that would
        // let a job advance with zero scenes.
        var emptyProfile = JobRenderModeProfiler.Build(
            new SceneRenderPlan(System.Guid.NewGuid(),
                System.Array.Empty<SceneRenderModeDecision>(),
                System.DateTimeOffset.UtcNow));

        var t = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.ScriptLocked,
            new JobLifecycleContext(ScriptHash: "h", ModeProfile: emptyProfile));

        t.Outcome.Should().Be(JobLifecycleOutcome.Stayed);
    }

    [Fact]
    public void Gate_ScriptLocked_WithRealProfile_AdvancesToRenderModePlanned()
    {
        var t = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.ScriptLocked,
            new JobLifecycleContext(ScriptHash: "h", ModeProfile: MockProfile(sceneCount: 3)));

        t.To.Should().Be(JobLifecycleStage.RenderModePlanned);
        t.Reason.Should().Contain("dominant=").And.Contain("scenes=3");
    }

    [Fact]
    public void Gate_RenderModePlanned_RequiresAssetRequirementCount()
    {
        var ctx = new JobLifecycleContext(ScriptHash: "h", ModeProfile: MockProfile(),
            AssetRequirementCount: 0);
        var t = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.RenderModePlanned, ctx);
        t.Outcome.Should().Be(JobLifecycleOutcome.Stayed);

        var ctx2 = ctx with { AssetRequirementCount = 5 };
        var t2 = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.RenderModePlanned, ctx2);
        t2.To.Should().Be(JobLifecycleStage.AssetsPlanned);
        t2.Reason.Should().Contain("5 asset slot");
    }

    [Fact]
    public void Gate_AssetsPlanned_RequiresReadinessRollup()
    {
        var t = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.AssetsPlanned,
            new JobLifecycleContext(ScriptHash: "h", AssetRequirementCount: 3));

        t.Outcome.Should().Be(JobLifecycleOutcome.Stayed);
        t.Reason.Should().Contain("Readiness");
    }

    [Fact]
    public void Gate_AssetsPlanned_WithReadiness_AdvancesToAssetsInFlight_RegardlessOfRegen()
    {
        // Stage 4 is "pipeline running" — even regen-in-flight is valid.
        // The HARD gate is 4→5, not 3→4.
        var t = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.AssetsPlanned,
            new JobLifecycleContext(Readiness: ReadyOf(reuse: 1, regen: 2)));

        t.To.Should().Be(JobLifecycleStage.AssetsInFlight);
        t.Reason.Should().Contain("regen=2");
    }

    // ─── THE GATE: Stage 4 → 5 hard rule ─────────────────────────────────

    [Fact]
    public void Gate_AssetsInFlight_NotReady_Stays_NotBlocked()
    {
        // Regen-in-flight = transient; coordinator stays, doesn't block.
        var t = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.AssetsInFlight,
            new JobLifecycleContext(Readiness: ReadyOf(reuse: 1, regen: 2)));

        t.Outcome.Should().Be(JobLifecycleOutcome.Stayed);
        t.Reason.Should().Contain("not ready").And.Contain("regen=2");
    }

    [Fact]
    public void Gate_AssetsInFlight_BlockedSlot_ReturnsBlockedOutcome()
    {
        // Hard block — operator intervention required.
        var t = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.AssetsInFlight,
            new JobLifecycleContext(Readiness: ReadyOf(reuse: 1, blocked: 1)));

        t.Outcome.Should().Be(JobLifecycleOutcome.Blocked);
        t.To.Should().Be(JobLifecycleStage.AssetsInFlight); // doesn't advance
        t.Reason.Should().Contain("BLOCK").And.Contain("retry budget");
        t.DidAdvance.Should().BeFalse();
    }

    [Fact]
    public void Gate_AssetsInFlight_AllReuseSoftFallback_AdvancesToAssetsReady()
    {
        // The hard gate cleared. Renderer may now start.
        var readiness = ReadyOf(reuse: 2, soft: 1, fallback: 1);
        readiness.IsReadyToRender.Should().BeTrue("precondition for this test");

        var t = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.AssetsInFlight,
            new JobLifecycleContext(Readiness: readiness));

        t.To.Should().Be(JobLifecycleStage.AssetsReady);
        t.Reason.Should().Contain("hard gate cleared").And.Contain("4 slot");
    }

    // ─── Stages 6 → 9 ────────────────────────────────────────────────────

    [Fact]
    public void Gate_AssetsReady_RequiresHasRenderIR()
    {
        var t1 = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.AssetsReady,
            new JobLifecycleContext(HasRenderIR: false));
        t1.Outcome.Should().Be(JobLifecycleOutcome.Stayed);

        var t2 = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.AssetsReady,
            new JobLifecycleContext(HasRenderIR: true));
        t2.To.Should().Be(JobLifecycleStage.RenderIRBuilt);
    }

    [Fact]
    public void Gate_RenderIRBuilt_RequiresRenderArtifactKey()
    {
        var t1 = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.RenderIRBuilt,
            new JobLifecycleContext());
        t1.Outcome.Should().Be(JobLifecycleOutcome.Stayed);

        var t2 = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.RenderIRBuilt,
            new JobLifecycleContext(RenderArtifactKey: "render/abc.mp4"));
        t2.To.Should().Be(JobLifecycleStage.RenderInProgress);
    }

    [Fact]
    public void Gate_RenderInProgress_RequiresBothConcatPlanAndEta()
    {
        var ctx0 = new JobLifecycleContext();
        JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.RenderInProgress, ctx0)
            .Outcome.Should().Be(JobLifecycleOutcome.Stayed);

        // Concat only — still not enough.
        var ctx1 = new JobLifecycleContext(ConcatPlanReady: true);
        JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.RenderInProgress, ctx1)
            .Reason.Should().Contain("EtaEstimate");

        // Both — advances.
        var ctx2 = new JobLifecycleContext(ConcatPlanReady: true, EtaEstimate: MockEta());
        JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.RenderInProgress, ctx2)
            .To.Should().Be(JobLifecycleStage.VideoLabComplete);
    }

    [Fact]
    public void Gate_VideoLabComplete_RequiresExportArtifactKey()
    {
        var t1 = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.VideoLabComplete,
            new JobLifecycleContext());
        t1.Outcome.Should().Be(JobLifecycleOutcome.Stayed);

        var t2 = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.VideoLabComplete,
            new JobLifecycleContext(ExportArtifactKey: "youtube://video123"));
        t2.To.Should().Be(JobLifecycleStage.ExportReady);
        t2.IsTerminal.Should().BeTrue();
    }

    [Fact]
    public void Gate_ExportReady_IsIdempotent()
    {
        var t = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.ExportReady,
            new JobLifecycleContext(ExportArtifactKey: "x"));
        t.Outcome.Should().Be(JobLifecycleOutcome.Stayed);
        t.Reason.Should().Contain("terminal");
    }

    // ─── Failure short-circuit ───────────────────────────────────────────

    [Fact]
    public void Failure_ShortCircuitsAtAnyStage()
    {
        // Even with full evidence, HasFailed produces a Failed outcome.
        var ctx = new JobLifecycleContext(
            ScriptHash: "h", ModeProfile: MockProfile(), AssetRequirementCount: 3,
            Readiness: ReadyOf(reuse: 3), HasRenderIR: true,
            RenderArtifactKey: "r", ConcatPlanReady: true, EtaEstimate: MockEta(),
            HasFailed: true, FailureReason: "ffmpeg crashed at scene 4");

        var t = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.RenderInProgress, ctx);

        t.Outcome.Should().Be(JobLifecycleOutcome.Failed);
        t.Reason.Should().Contain("ffmpeg crashed at scene 4");
        t.IsTerminal.Should().BeTrue();
    }

    // ─── Determinism ─────────────────────────────────────────────────────

    [Fact]
    public void TryAdvance_Determinism_RepeatedCallsIdentical()
    {
        var ctx = new JobLifecycleContext(ScriptHash: "h", ModeProfile: MockProfile());
        var a = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.ScriptLocked, ctx);
        var b = JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.ScriptLocked, ctx);
        a.Should().Be(b);
    }

    // ─── Fixed-point drive: end-to-end ───────────────────────────────────

    [Fact]
    public void AdvanceToFixedPoint_FullEvidence_DrivesCreatedToExportReady()
    {
        // The capstone fact: with every cognitive surface populated, one
        // call drives the job through ALL 9 stages.
        var ctx = new JobLifecycleContext(
            ScriptHash:            "abc123def456",
            ModeProfile:           MockProfile(sceneCount: 4, blenderScenes: 1),
            AssetRequirementCount: 4,
            Readiness:             ReadyOf(reuse: 3, soft: 1),
            HasRenderIR:           true,
            RenderArtifactKey:     "render/job.mp4",
            ConcatPlanReady:       true,
            EtaEstimate:           MockEta(),
            ExportArtifactKey:     "youtube://video123");

        var trace = JobLifecycleCoordinator.AdvanceToFixedPoint(JobLifecycleStage.Created, ctx);

        trace.Last().To.Should().Be(JobLifecycleStage.ExportReady);
        trace.Last().IsTerminal.Should().BeTrue();
        trace.Count(t => t.DidAdvance).Should().Be(9, "exactly 9 stages traversed");
    }

    [Fact]
    public void AdvanceToFixedPoint_StopsAtBlocked_WithoutAdvancingFurther()
    {
        var ctx = new JobLifecycleContext(
            ScriptHash:            "h",
            ModeProfile:           MockProfile(),
            AssetRequirementCount: 3,
            Readiness:             ReadyOf(reuse: 1, blocked: 1),
            HasRenderIR:           true,                  // present but unreachable
            RenderArtifactKey:     "render/x.mp4",
            ConcatPlanReady:       true,
            EtaEstimate:           MockEta(),
            ExportArtifactKey:     "youtube://x");

        var trace = JobLifecycleCoordinator.AdvanceToFixedPoint(JobLifecycleStage.Created, ctx);

        trace.Last().Outcome.Should().Be(JobLifecycleOutcome.Blocked);
        trace.Last().From.Should().Be(JobLifecycleStage.AssetsInFlight);
        // Must NOT have reached AssetsReady or beyond.
        trace.Should().NotContain(t => t.To >= JobLifecycleStage.AssetsReady && t.DidAdvance);
    }

    [Fact]
    public void AdvanceToFixedPoint_StopsAtFirstMissingEvidence()
    {
        // Evidence missing at Stage 6 → trace must stop there even if Stage 7+
        // evidence is present (you can't render an IR you haven't built).
        var ctx = new JobLifecycleContext(
            ScriptHash:            "h",
            ModeProfile:           MockProfile(),
            AssetRequirementCount: 2,
            Readiness:             ReadyOf(reuse: 2),
            HasRenderIR:           false,                  // ← gap
            RenderArtifactKey:     "render/x.mp4",
            ConcatPlanReady:       true,
            EtaEstimate:           MockEta(),
            ExportArtifactKey:     "youtube://x");

        var trace = JobLifecycleCoordinator.AdvanceToFixedPoint(JobLifecycleStage.Created, ctx);

        trace.Last().From.Should().Be(JobLifecycleStage.AssetsReady);
        trace.Last().Outcome.Should().Be(JobLifecycleOutcome.Stayed);
        trace.Last().Reason.Should().Contain("RenderIR not built");
    }

    [Fact]
    public void AdvanceToFixedPoint_PartialEvidence_AdvancesAsFarAsPossible()
    {
        // Operator wants to see "given what's known right now, how far can
        // I get?". With Stage 1-4 evidence only, fixed-point should land at
        // AssetsInFlight (the last stage whose gate cleared).
        var ctx = new JobLifecycleContext(
            ScriptHash:            "h",
            ModeProfile:           MockProfile(),
            AssetRequirementCount: 2,
            Readiness:             ReadyOf(reuse: 1, regen: 1)); // not ready yet

        var trace = JobLifecycleCoordinator.AdvanceToFixedPoint(JobLifecycleStage.Created, ctx);

        var lastAdvance = trace.Last(t => t.DidAdvance);
        lastAdvance.To.Should().Be(JobLifecycleStage.AssetsInFlight);
        trace.Last().Outcome.Should().Be(JobLifecycleOutcome.Stayed);
    }

    // ─── Monotonicity: never goes backward ───────────────────────────────

    [Fact]
    public void TryAdvance_NeverReturnsAStageLowerThanCurrent()
    {
        // Defensive sweep across every stage with empty context. The
        // coordinator must NEVER return To < From for any input.
        foreach (JobLifecycleStage stage in System.Enum.GetValues(typeof(JobLifecycleStage)))
        {
            var t = JobLifecycleCoordinator.TryAdvance(stage, new JobLifecycleContext());
            ((int)t.To).Should().BeGreaterThanOrEqualTo((int)t.From,
                because: $"monotonicity invariant for stage {stage}");
        }
    }

    [Fact]
    public void TryAdvance_NullContext_Throws()
    {
        var ex = Record.Exception(() =>
            JobLifecycleCoordinator.TryAdvance(JobLifecycleStage.Created, null!));
        ex.Should().BeOfType<System.ArgumentNullException>();
    }

    // ─────────────────────────────────────────────────────────────────────
    // ARCHITECTURE-REVIEW GUARD RULE (named explicitly so future readers
    // see the contract, not just infer it from the gate behaviour):
    //
    //     "If assets not ready → rendering WILL NOT start."
    //
    // This is the single sentence the entire VL.cog.reuse + VL.cog.lifecycle
    // arc was built to enforce. The test sweeps EVERY non-ready readiness
    // shape (regen-only, blocked-only, mixed, empty) and asserts the
    // coordinator NEVER transitions past Stage 5 (AssetsReady), regardless
    // of how much downstream evidence is supplied.
    // ─────────────────────────────────────────────────────────────────────
    [Fact]
    public void IfAssetsNotReady_RenderingWillNotStart_HardRule()
    {
        // Every other downstream surface is fully populated — only Readiness
        // is in a not-ready shape. The hard rule must hold regardless.
        var fullDownstreamEvidence = new
        {
            ScriptHash            = "h",
            ModeProfile           = MockProfile(sceneCount: 3),
            AssetRequirementCount = 3,
            HasRenderIR           = true,
            RenderArtifactKey     = "render/x.mp4",
            ConcatPlanReady       = true,
            EtaEstimate           = MockEta(),
            ExportArtifactKey     = "youtube://x",
        };

        var notReadyShapes = new[]
        {
            ("regen-only",        ReadyOf(reuse: 0, regen: 2)),
            ("regen-mixed",       ReadyOf(reuse: 2, regen: 1)),
            ("blocked-only",      ReadyOf(reuse: 0, blocked: 1)),
            ("blocked-mixed",     ReadyOf(reuse: 3, blocked: 1)),
            ("regen-and-blocked", ReadyOf(reuse: 1, regen: 1, blocked: 1)),
            ("empty",             ReadyOf(reuse: 0)),
        };

        foreach (var (label, readiness) in notReadyShapes)
        {
            readiness.IsReadyToRender.Should().BeFalse(because: $"shape '{label}' is intentionally not-ready");

            var ctx = new JobLifecycleContext(
                ScriptHash:            fullDownstreamEvidence.ScriptHash,
                ModeProfile:           fullDownstreamEvidence.ModeProfile,
                AssetRequirementCount: fullDownstreamEvidence.AssetRequirementCount,
                Readiness:             readiness,
                HasRenderIR:           fullDownstreamEvidence.HasRenderIR,
                RenderArtifactKey:     fullDownstreamEvidence.RenderArtifactKey,
                ConcatPlanReady:       fullDownstreamEvidence.ConcatPlanReady,
                EtaEstimate:           fullDownstreamEvidence.EtaEstimate,
                ExportArtifactKey:     fullDownstreamEvidence.ExportArtifactKey);

            var trace = JobLifecycleCoordinator.AdvanceToFixedPoint(JobLifecycleStage.Created, ctx);

            // 1. The job MUST NOT reach RenderIRBuilt or anything beyond it.
            trace.Should().NotContain(
                t => t.DidAdvance && (int)t.To >= (int)JobLifecycleStage.RenderIRBuilt,
                because: $"shape '{label}': rendering WILL NOT start when assets not ready");

            // 2. The job MUST NOT even reach AssetsReady.
            trace.Should().NotContain(
                t => t.DidAdvance && t.To == JobLifecycleStage.AssetsReady,
                because: $"shape '{label}': hard gate must reject not-ready readiness");

            // 3. The trace must terminate at AssetsInFlight (Stayed or Blocked).
            var last = trace.Last();
            last.From.Should().Be(JobLifecycleStage.AssetsInFlight,
                because: $"shape '{label}': fixed point pinned at the hard gate");
            last.Outcome.Should().BeOneOf(JobLifecycleOutcome.Stayed, JobLifecycleOutcome.Blocked);
            last.DidAdvance.Should().BeFalse();
        }
    }
}
