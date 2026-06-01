// VL.cog.decision.tests — Innovation 4.9 test pack: RenderDecisionEngine.
//
// Locks the contract:
//
//   Priority cascade (ExactReuse > VoiceOnlyReRender > FreshRender):
//    1. Exact DNA match wins even when cousins are also present.
//    2. Structural cousin wins over fresh-render when no DNA match.
//    3. Empty pool → FreshRender with confidence 1.0.
//
//   Confidence calibration (VoiceOnly only):
//    4. ExactReuse confidence is exactly 1.0.
//    5. <24h cousin → recency=1.0 → confidence = 0.5 + 0.4 + density-bonus.
//    6. ≥30d cousin → recency=0.1 → confidence = 0.5 + 0.04 + density-bonus.
//    7. Density bonus scales linearly to 0.1 at neighborCount≥10.
//    8. Confidence is capped at 1.0.
//
//   Policy gates:
//    9. MinConfidenceForVoiceOnly downgrades VoiceOnly → FreshRender when below floor.
//   10. MaxNeighborAge filters stale cousins before tier-2 evaluation.
//   11. RequireExactIntentMatch=true filters intent-mismatched cousins.
//   12. Savings = ratio × closest.ActualWallTimeMs.
//
//   Guards:
//   13. Null request / null candidates throws.
//   14. Empty target DNA / structural fingerprint throws.
//   15. Ratio out of [0,1] throws.
//   16. MinConfidenceForVoiceOnly out of [0,1] throws.

using System;
using System.Collections.Generic;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class RenderDecisionEngineTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static StructuralNeighborCandidate Cand(
        string dna, string structural,
        long wallMs = 10_000,
        DateTimeOffset? completedAt = null,
        UserRenderIntent intent = UserRenderIntent.NewsExplainer,
        RenderMode mode = RenderMode.Slideshow,
        Guid? jobId = null,
        string? scriptHash = null) =>
        new(
            JobId:                 jobId ?? Guid.NewGuid(),
            StructuralFingerprint: structural,
            DnaFingerprint:        dna,
            ScriptHash:            scriptHash ?? $"script-{Guid.NewGuid():N}",
            Intent:                intent,
            DominantMode:          mode,
            ActualWallTimeMs:      wallMs,
            CompletedAtUtc:        completedAt ?? Now.AddHours(-1));

    private static RenderDecisionRequest Req(string dna = "dnaTarget", string structural = "structTarget") =>
        new(
            TargetDnaFingerprint:        dna,
            TargetStructuralFingerprint: structural,
            TargetIntent:                UserRenderIntent.NewsExplainer,
            TargetMode:                  RenderMode.Slideshow);

    // ─── priority cascade ──────────────────────────────────────────────

    [Fact]
    public void Decide_returns_ExactReuse_when_DNA_fingerprint_matches()
    {
        var matchId = Guid.NewGuid();
        var pool = new[]
        {
            Cand(dna: "dnaTarget", structural: "structTarget", wallMs: 42_000, jobId: matchId),
        };

        var d = RenderDecisionEngine.Decide(Req(), pool, Now);

        d.Decision.Should().Be(RenderDecision.ExactReuse);
        d.Confidence.Should().Be(1.0);
        d.MatchedJobId.Should().Be(matchId);
        d.EstimatedSavingsMs.Should().Be(42_000, "exact reuse saves the entire prior wall-time");
        d.Reason.Should().Contain("Exact DNA match");
    }

    [Fact]
    public void Decide_prefers_ExactReuse_over_cousin_even_when_both_exist()
    {
        var exactId = Guid.NewGuid();
        var pool = new[]
        {
            Cand(dna: "dnaOther",  structural: "structTarget", jobId: Guid.NewGuid()), // a cousin
            Cand(dna: "dnaTarget", structural: "structTarget", jobId: exactId),        // exact
        };

        var d = RenderDecisionEngine.Decide(Req(), pool, Now);

        d.Decision.Should().Be(RenderDecision.ExactReuse);
        d.MatchedJobId.Should().Be(exactId);
    }

    [Fact]
    public void Decide_returns_VoiceOnlyReRender_when_only_structural_cousin_exists()
    {
        var cousinId = Guid.NewGuid();
        var pool = new[]
        {
            Cand(dna: "dnaOther", structural: "structTarget",
                 wallMs: 20_000, completedAt: Now.AddHours(-2), jobId: cousinId),
        };

        var d = RenderDecisionEngine.Decide(Req(), pool, Now);

        d.Decision.Should().Be(RenderDecision.VoiceOnlyReRender);
        d.MatchedJobId.Should().Be(cousinId);
        d.EstimatedSavingsMs.Should().Be(13_000, "0.65 × 20_000");
        d.Reason.Should().Contain("structural cousin");
    }

    [Fact]
    public void Decide_returns_FreshRender_when_pool_is_empty()
    {
        var d = RenderDecisionEngine.Decide(Req(), Array.Empty<StructuralNeighborCandidate>(), Now);

        d.Decision.Should().Be(RenderDecision.FreshRender);
        d.Confidence.Should().Be(1.0);
        d.MatchedJobId.Should().BeNull();
        d.EstimatedSavingsMs.Should().Be(0);
        d.Reason.Should().Contain("fresh render required");
    }

    [Fact]
    public void Decide_returns_FreshRender_when_no_DNA_match_and_no_structural_match()
    {
        var pool = new[]
        {
            Cand(dna: "dnaOther", structural: "structOther"),
        };

        var d = RenderDecisionEngine.Decide(Req(), pool, Now);

        d.Decision.Should().Be(RenderDecision.FreshRender);
    }

    [Fact]
    public void Decide_picks_most_recent_cousin_as_match()
    {
        var oldId    = Guid.NewGuid();
        var newId    = Guid.NewGuid();
        var pool = new[]
        {
            Cand(dna: "dnaA", structural: "structTarget", completedAt: Now.AddDays(-5),  jobId: oldId),
            Cand(dna: "dnaB", structural: "structTarget", completedAt: Now.AddHours(-1), jobId: newId),
        };

        var d = RenderDecisionEngine.Decide(Req(), pool, Now);

        d.MatchedJobId.Should().Be(newId);
    }

    // ─── confidence calibration ───────────────────────────────────────

    [Fact]
    public void Confidence_is_one_for_fresh_under_24h_cousin_with_high_density()
    {
        var pool = new List<StructuralNeighborCandidate>();
        for (var i = 0; i < 10; i++)
            pool.Add(Cand(dna: $"dna{i}", structural: "structTarget",
                          completedAt: Now.AddMinutes(-30 - i)));

        var d = RenderDecisionEngine.Decide(Req(), pool, Now);

        d.Decision.Should().Be(RenderDecision.VoiceOnlyReRender);
        // 0.5 + 0.4·1.0 + 0.1·1.0 = 1.0
        d.Confidence.Should().BeApproximately(1.0, 1e-9);
    }

    [Fact]
    public void Confidence_drops_for_old_low_density_cousin()
    {
        var pool = new[]
        {
            Cand(dna: "dnaOther", structural: "structTarget", completedAt: Now.AddDays(-60)),
        };

        var d = RenderDecisionEngine.Decide(Req(), pool, Now);

        d.Decision.Should().Be(RenderDecision.VoiceOnlyReRender);
        // 0.5 + 0.4·0.1 + 0.1·(1/10) = 0.5 + 0.04 + 0.01 = 0.55
        d.Confidence.Should().BeApproximately(0.55, 1e-9);
    }

    [Fact]
    public void Confidence_recency_buckets_match_spec()
    {
        // <24h
        var fresh = RenderDecisionEngine.Decide(Req(),
            new[] { Cand(dna: "dnaO", structural: "structTarget", completedAt: Now.AddHours(-1)) },
            Now);
        // 0.5 + 0.4·1.0 + 0.1·0.1 = 0.91
        fresh.Confidence.Should().BeApproximately(0.91, 1e-9);

        // 1d–7d
        var week = RenderDecisionEngine.Decide(Req(),
            new[] { Cand(dna: "dnaO", structural: "structTarget", completedAt: Now.AddDays(-3)) },
            Now);
        // 0.5 + 0.4·0.7 + 0.1·0.1 = 0.79
        week.Confidence.Should().BeApproximately(0.79, 1e-9);

        // 7d–30d
        var month = RenderDecisionEngine.Decide(Req(),
            new[] { Cand(dna: "dnaO", structural: "structTarget", completedAt: Now.AddDays(-15)) },
            Now);
        // 0.5 + 0.4·0.4 + 0.1·0.1 = 0.67
        month.Confidence.Should().BeApproximately(0.67, 1e-9);
    }

    // ─── policy gates ────────────────────────────────────────────────

    [Fact]
    public void Decide_downgrades_to_FreshRender_when_confidence_below_floor()
    {
        var pool = new[]
        {
            // very old, low density → confidence ≈ 0.55
            Cand(dna: "dnaOther", structural: "structTarget", completedAt: Now.AddDays(-90)),
        };

        var d = RenderDecisionEngine.Decide(
            Req(), pool, Now,
            new RenderDecisionPolicy(MinConfidenceForVoiceOnly: 0.8));

        d.Decision.Should().Be(RenderDecision.FreshRender);
        d.Reason.Should().Contain("downgraded to FreshRender");
    }

    [Fact]
    public void Decide_keeps_VoiceOnly_when_confidence_at_or_above_floor()
    {
        var pool = new[]
        {
            Cand(dna: "dnaOther", structural: "structTarget", completedAt: Now.AddHours(-1)),
        };

        var d = RenderDecisionEngine.Decide(
            Req(), pool, Now,
            new RenderDecisionPolicy(MinConfidenceForVoiceOnly: 0.5));

        d.Decision.Should().Be(RenderDecision.VoiceOnlyReRender);
    }

    [Fact]
    public void Decide_filters_stale_cousins_via_MaxNeighborAge()
    {
        var pool = new[]
        {
            Cand(dna: "dnaOther", structural: "structTarget", completedAt: Now.AddDays(-10)),
        };

        var d = RenderDecisionEngine.Decide(
            Req(), pool, Now,
            new RenderDecisionPolicy(MaxNeighborAge: TimeSpan.FromDays(7)));

        d.Decision.Should().Be(RenderDecision.FreshRender,
            "cousin is older than the staleness window");
    }

    [Fact]
    public void Decide_filters_intent_mismatched_cousins_when_strict()
    {
        var pool = new[]
        {
            Cand(dna: "dnaOther", structural: "structTarget",
                 intent: UserRenderIntent.MythologicalEpic,
                 completedAt: Now.AddHours(-1)),
        };

        var strict = RenderDecisionEngine.Decide(Req(), pool, Now);
        strict.Decision.Should().Be(RenderDecision.FreshRender);

        var relaxed = RenderDecisionEngine.Decide(
            Req(), pool, Now,
            new RenderDecisionPolicy(RequireExactIntentMatch: false));
        relaxed.Decision.Should().Be(RenderDecision.VoiceOnlyReRender);
    }

    [Fact]
    public void Decide_savings_uses_configured_ratio()
    {
        var pool = new[]
        {
            Cand(dna: "dnaOther", structural: "structTarget",
                 wallMs: 100_000, completedAt: Now.AddHours(-1)),
        };

        var d = RenderDecisionEngine.Decide(
            Req(), pool, Now,
            new RenderDecisionPolicy(VoiceOnlyReRenderSavingsRatio: 0.5));

        d.EstimatedSavingsMs.Should().Be(50_000);
    }

    // ─── purity ──────────────────────────────────────────────────────

    [Fact]
    public void Decide_is_pure_same_inputs_yield_same_output()
    {
        var pool = new[]
        {
            Cand(dna: "dnaOther", structural: "structTarget", completedAt: Now.AddHours(-1)),
        };

        var a = RenderDecisionEngine.Decide(Req(), pool, Now);
        var b = RenderDecisionEngine.Decide(Req(), pool, Now);

        a.Decision.Should().Be(b.Decision);
        a.Confidence.Should().Be(b.Confidence);
        a.MatchedJobId.Should().Be(b.MatchedJobId);
        a.EstimatedSavingsMs.Should().Be(b.EstimatedSavingsMs);
    }

    // ─── guards ──────────────────────────────────────────────────────

    [Fact]
    public void Decide_throws_when_request_is_null()
    {
        var act = () => RenderDecisionEngine.Decide(
            null!, Array.Empty<StructuralNeighborCandidate>(), Now);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Decide_throws_when_candidates_is_null()
    {
        var act = () => RenderDecisionEngine.Decide(Req(), null!, Now);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Decide_throws_when_target_DNA_blank()
    {
        var act = () => RenderDecisionEngine.Decide(
            Req(dna: ""), Array.Empty<StructuralNeighborCandidate>(), Now);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Decide_throws_when_target_structural_blank()
    {
        var act = () => RenderDecisionEngine.Decide(
            Req(structural: "   "), Array.Empty<StructuralNeighborCandidate>(), Now);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Decide_throws_when_ratio_out_of_range()
    {
        var act = () => RenderDecisionEngine.Decide(
            Req(), Array.Empty<StructuralNeighborCandidate>(), Now,
            new RenderDecisionPolicy(VoiceOnlyReRenderSavingsRatio: 1.5));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Decide_throws_when_min_confidence_out_of_range()
    {
        var act = () => RenderDecisionEngine.Decide(
            Req(), Array.Empty<StructuralNeighborCandidate>(), Now,
            new RenderDecisionPolicy(MinConfidenceForVoiceOnly: -0.1));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ─── lint ────────────────────────────────────────────────────────

    [Fact]
    public void RenderDecisionEngine_lives_in_VideoLab_namespace()
    {
        typeof(RenderDecisionEngine).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(RenderDecision).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(RenderDecisionResult).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }
}
