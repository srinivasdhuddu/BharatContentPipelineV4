// VL.cog.shortcircuit — Innovation 4.5 test pack: Cache-Hit Short-Circuit.
//
// Locks the planner's six invariants:
//   1. PURE — same inputs ⇒ same decision (incl. nowUtc).
//   2. NULL HIT ⇒ NoCacheHit (never throws, never short-circuits).
//   3. INTENT GUARD — mismatched intent on a hit ⇒ BlockedByIntentMismatch
//      (default policy). Override flag relaxes it.
//   4. STALENESS GUARD — when policy.MaxCacheAge is set, hits older than
//      threshold ⇒ BlockedByStaleness.
//   5. SAVINGS GUARD — when policy.MinEstimatedSavingsMs > 0, low-savings
//      hits ⇒ BlockedByPolicy.
//   6. APPROVED carries the right SourceJobId / age / savings / Reason
//      and ShouldShortCircuit==true.
//
// Plus a namespace + stable-ordinal lint to prevent silent enum drift.

using System;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class RenderShortCircuitPlannerTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
    private const string Fp = "deadbeef" + "cafebabe" + "00000000" + "11111111"
                            + "22222222" + "33333333" + "44444444" + "55555555";

    // ─── 1. Null hit → NoCacheHit ────────────────────────────────────────

    [Fact]
    public void Plan_NullHit_ProducesNoCacheHitVerdict()
    {
        var plan = BuildPlan();

        var d = RenderShortCircuitPlanner.Plan(
            Fp, UserRenderIntent.Parallax2_5D, plan, hit: null, nowUtc: Now);

        d.Verdict.Should().Be(RenderShortCircuitVerdict.NoCacheHit);
        d.ShouldShortCircuit.Should().BeFalse();
        d.SourceJobId.Should().BeNull();
        d.EstimatedSavingsMs.Should().Be(0);
        d.Fingerprint.Should().Be(Fp);
    }

    // ─── 2. Approved happy path ──────────────────────────────────────────

    [Fact]
    public void Plan_FreshHit_MatchingIntent_ApprovesShortCircuit()
    {
        var plan = BuildPlan(p50Ms: 60_000);
        var hit = MakeHit(intent: UserRenderIntent.Parallax2_5D, completedAt: Now.AddHours(-2));

        var d = RenderShortCircuitPlanner.Plan(
            Fp, UserRenderIntent.Parallax2_5D, plan, hit, nowUtc: Now);

        d.Verdict.Should().Be(RenderShortCircuitVerdict.Approved);
        d.ShouldShortCircuit.Should().BeTrue();
        d.SourceJobId.Should().Be(hit.SourceJobId);
        d.CachedAtUtc.Should().Be(hit.CompletedAtUtc);
        d.CachedActualWallTimeMs.Should().Be(hit.ActualWallTimeMs);
        // savings = 60000 − 500 (default copy cost) = 59500
        d.EstimatedSavingsMs.Should().Be(59_500);
        d.Reason.Should().Contain("savings=");
    }

    // ─── 3. Intent mismatch (default policy) ─────────────────────────────

    [Fact]
    public void Plan_IntentMismatch_DefaultPolicy_BlocksShortCircuit()
    {
        var plan = BuildPlan();
        var hit = MakeHit(intent: UserRenderIntent.SlideshowFast, completedAt: Now.AddHours(-1));

        var d = RenderShortCircuitPlanner.Plan(
            Fp, UserRenderIntent.Parallax2_5D, plan, hit, nowUtc: Now);

        d.Verdict.Should().Be(RenderShortCircuitVerdict.BlockedByIntentMismatch);
        d.ShouldShortCircuit.Should().BeFalse();
        d.SourceJobId.Should().Be(hit.SourceJobId); // forensics still surfaced
        d.EstimatedSavingsMs.Should().Be(0);
        d.Reason.Should().Contain("intent");
    }

    [Fact]
    public void Plan_IntentMismatch_PolicyRelaxed_AllowsApproval()
    {
        var plan = BuildPlan(p50Ms: 60_000);
        var hit = MakeHit(intent: UserRenderIntent.SlideshowFast, completedAt: Now.AddHours(-1));
        var policy = new RenderShortCircuitPolicy(RequireExactIntentMatch: false);

        var d = RenderShortCircuitPlanner.Plan(
            Fp, UserRenderIntent.Parallax2_5D, plan, hit, policy, Now);

        d.Verdict.Should().Be(RenderShortCircuitVerdict.Approved);
        d.ShouldShortCircuit.Should().BeTrue();
    }

    // ─── 4. Staleness guard ──────────────────────────────────────────────

    [Fact]
    public void Plan_StaleHit_OlderThanMaxCacheAge_BlocksShortCircuit()
    {
        var plan = BuildPlan();
        // Hit completed 10 days ago, policy says max 7 days
        var hit = MakeHit(intent: UserRenderIntent.Parallax2_5D, completedAt: Now.AddDays(-10));
        var policy = new RenderShortCircuitPolicy(MaxCacheAge: TimeSpan.FromDays(7));

        var d = RenderShortCircuitPlanner.Plan(
            Fp, UserRenderIntent.Parallax2_5D, plan, hit, policy, Now);

        d.Verdict.Should().Be(RenderShortCircuitVerdict.BlockedByStaleness);
        d.ShouldShortCircuit.Should().BeFalse();
        d.SourceJobId.Should().Be(hit.SourceJobId);
        d.Reason.Should().Contain("old");
    }

    [Fact]
    public void Plan_NullMaxCacheAge_TreatsAllHitsAsFresh()
    {
        var plan = BuildPlan(p50Ms: 30_000);
        // 1 year old — would be stale under any normal policy
        var hit = MakeHit(intent: UserRenderIntent.Parallax2_5D, completedAt: Now.AddDays(-365));
        var policy = new RenderShortCircuitPolicy(MaxCacheAge: null);

        var d = RenderShortCircuitPlanner.Plan(
            Fp, UserRenderIntent.Parallax2_5D, plan, hit, policy, Now);

        d.Verdict.Should().Be(RenderShortCircuitVerdict.Approved);
        d.ShouldShortCircuit.Should().BeTrue();
    }

    // ─── 5. Savings floor ────────────────────────────────────────────────

    [Fact]
    public void Plan_SavingsBelowThreshold_BlocksByPolicy()
    {
        // P50 = 1000ms, copy cost = 500ms → savings = 500ms.
        // Threshold = 5000ms → policy block.
        var plan = BuildPlan(p50Ms: 1_000);
        var hit = MakeHit(intent: UserRenderIntent.Parallax2_5D, completedAt: Now.AddHours(-1));
        var policy = new RenderShortCircuitPolicy(MinEstimatedSavingsMs: 5_000);

        var d = RenderShortCircuitPlanner.Plan(
            Fp, UserRenderIntent.Parallax2_5D, plan, hit, policy, Now);

        d.Verdict.Should().Be(RenderShortCircuitVerdict.BlockedByPolicy);
        d.ShouldShortCircuit.Should().BeFalse();
        d.EstimatedSavingsMs.Should().Be(500);
        d.Reason.Should().Contain("threshold");
    }

    [Fact]
    public void Plan_SavingsAtOrAboveThreshold_Approves()
    {
        // P50 = 6000ms, copy cost = 500ms → savings = 5500ms.
        // Threshold = 5000ms → approved.
        var plan = BuildPlan(p50Ms: 6_000);
        var hit = MakeHit(intent: UserRenderIntent.Parallax2_5D, completedAt: Now.AddHours(-1));
        var policy = new RenderShortCircuitPolicy(MinEstimatedSavingsMs: 5_000);

        var d = RenderShortCircuitPlanner.Plan(
            Fp, UserRenderIntent.Parallax2_5D, plan, hit, policy, Now);

        d.Verdict.Should().Be(RenderShortCircuitVerdict.Approved);
        d.EstimatedSavingsMs.Should().Be(5_500);
    }

    // ─── 6. Determinism + null/blank guards ─────────────────────────────

    [Fact]
    public void Plan_IsDeterministic()
    {
        var plan = BuildPlan(p50Ms: 60_000);
        var hit  = MakeHit(intent: UserRenderIntent.Parallax2_5D, completedAt: Now.AddHours(-3));

        var d1 = RenderShortCircuitPlanner.Plan(Fp, UserRenderIntent.Parallax2_5D, plan, hit, nowUtc: Now);
        var d2 = RenderShortCircuitPlanner.Plan(Fp, UserRenderIntent.Parallax2_5D, plan, hit, nowUtc: Now);

        d1.Should().BeEquivalentTo(d2);
    }

    [Fact]
    public void Plan_BlankFingerprint_Throws()
    {
        var plan = BuildPlan();
        FluentActions.Invoking(() =>
            RenderShortCircuitPlanner.Plan("", UserRenderIntent.Parallax2_5D, plan, hit: null, nowUtc: Now))
            .Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Plan_NullPlan_Throws()
    {
        FluentActions.Invoking(() =>
            RenderShortCircuitPlanner.Plan(Fp, UserRenderIntent.Parallax2_5D, plan: null!, hit: null, nowUtc: Now))
            .Should().Throw<ArgumentNullException>();
    }

    // ─── 7. Custom copy cost honoured ───────────────────────────────────

    [Fact]
    public void Plan_CustomCopyCost_FlowsIntoSavings()
    {
        var plan = BuildPlan(p50Ms: 10_000);
        var hit = MakeHit(intent: UserRenderIntent.Parallax2_5D, completedAt: Now.AddHours(-1));
        var policy = new RenderShortCircuitPolicy(EstimatedCopyCostMs: 2_500);

        var d = RenderShortCircuitPlanner.Plan(
            Fp, UserRenderIntent.Parallax2_5D, plan, hit, policy, Now);

        d.Verdict.Should().Be(RenderShortCircuitVerdict.Approved);
        d.EstimatedSavingsMs.Should().Be(7_500); // 10000 − 2500
    }

    // ─── 8. Lint: namespace + stable enum ordinals ───────────────────────

    [Fact]
    public void Wiring_TypesLiveInSharedLibraryVideoLab()
    {
        typeof(RenderShortCircuitPlanner).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(RenderShortCircuitDecision).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(RenderShortCircuitPolicy).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");

        // Stable persisted ordinals — never reorder.
        ((int)RenderShortCircuitVerdict.NoCacheHit).Should().Be(0);
        ((int)RenderShortCircuitVerdict.Approved).Should().Be(1);
        ((int)RenderShortCircuitVerdict.BlockedByIntentMismatch).Should().Be(2);
        ((int)RenderShortCircuitVerdict.BlockedByStaleness).Should().Be(3);
        ((int)RenderShortCircuitVerdict.BlockedByPolicy).Should().Be(4);
    }

    // ─── helpers ─────────────────────────────────────────────────────────

    private static JobCognitivePlan BuildPlan(double p50Ms = 60_000)
    {
        // Use the real orchestrator — minimal scenes, then surgically swap
        // the Eta record so the planner sees the requested P50 verbatim.
        var modePlan = new SceneRenderPlan(
            Guid.NewGuid(),
            new[]
            {
                new SceneRenderModeDecision(1, RenderMode.Parallax2_5D, 0.85f, new[] { "test" }),
                new SceneRenderModeDecision(2, RenderMode.Parallax2_5D, 0.85f, new[] { "test" }),
            },
            DateTimeOffset.UtcNow);

        var caps = new[]
        {
            new RenderEngineCapability("ffmpeg", new[] { RenderMode.Parallax2_5D }, false, 32, 0, true, 0),
        };

        var scenes = new[]
        {
            new SceneAssetIntent(1, new[] { "priest" }, Array.Empty<string>(), "temple", true,  true),
            new SceneAssetIntent(2, new[] { "priest" }, Array.Empty<string>(), "temple", true,  false),
        };

        AssetCandidatePool pool = _ => new[] { new AssetCandidate("cand-perfect", 0.95, 0.90, false) };

        var plan = JobCognitiveOrchestrator.Run(new JobCognitiveRequest(
            JobId: Guid.NewGuid(),
            ScriptHash: "h-test",
            ModePlan: modePlan,
            Capabilities: caps,
            SceneIntents: scenes,
            CandidatePool: pool));

        // Override the ETA to the requested P50.
        var newEta = new JobEtaEstimate(
            AssetCostMs: 0, QueueCostMs: 0, BlenderCostMs: 0, RenderCostMs: 0,
            P50Ms: p50Ms, P90Ms: p50Ms * 1.4,
            Confidence: 0.8, IsRenderable: true, Breakdown: "—");
        return plan with { Eta = newEta };
    }

    private static RenderOutputCacheEntry MakeHit(
        UserRenderIntent intent,
        DateTimeOffset completedAt,
        long actualWallTimeMs = 55_000) =>
        new(
            Fingerprint:      Fp,
            SourceJobId:      Guid.Parse("11111111-2222-3333-4444-555555555555"),
            ScriptHash:       "h-test",
            Intent:           intent,
            DominantMode:     RenderMode.Parallax2_5D,
            TotalSceneCount:  3,
            ActualWallTimeMs: actualWallTimeMs,
            CompletedAtUtc:   completedAt,
            HitCount:         0);
}
