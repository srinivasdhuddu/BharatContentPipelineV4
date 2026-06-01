// VL.cog.reuse — Functional facts for AssetReuseEngine.
//
// Pins the architecture-review thresholds and fallback cascade:
//     reuse iff (Similarity ≥ 0.92  AND  Suitability ≥ 0.85)
//     else fallback-to-library if a curated library candidate exists
//     else regenerate (within retry budget)
//     else block (hard gate)

using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class AssetReuseEngineTests
{
    private static AssetRequirement Req(int attempts = 0, int max = 3) =>
        new(SlotId: "scene-1.bg", Kind: "background",
            RegenerationAttempts: attempts, MaxRegenerationAttempts: max);

    private static AssetCandidate C(string id, double sim, double suit, bool library = false) =>
        new(AssetId: id, SimilarityScore: sim, SuitabilityScore: suit, IsLibraryFallback: library);

    // ─── Single-slot decision policy ─────────────────────────────────────

    [Fact]
    public void Reuse_WhenCandidateClearsBothThresholds()
    {
        var v = AssetReuseEngine.Decide(Req(), new[] { C("a", 0.95, 0.90) });

        v.Decision.Should().Be(AssetReuseDecision.Reuse);
        v.Chosen!.AssetId.Should().Be("a");
        v.ChosenCombinedScore.Should().BeGreaterThan(0);
    }

    [Fact]
    public void SoftReuse_WhenSimilarityBelowStrict_ButCandidateClearsSoftThresholds()
    {
        // 0.91 < 0.92 strict, but 0.91 ≥ 0.80 soft AND 1.00 ≥ 0.80 soft.
        // Architecture review §"SoftReuseThreshold": accept with micro-adjust
        // rather than burn a full regeneration cycle.
        var v = AssetReuseEngine.Decide(Req(), new[] { C("a", 0.91, 1.00) });

        v.Decision.Should().Be(AssetReuseDecision.SoftReuse);
        v.Chosen!.AssetId.Should().Be("a");
        v.Reason.Should().Contain("micro-adjust");
    }

    [Fact]
    public void SoftReuse_WhenSuitabilityBelowStrict_ButCandidateClearsSoftThresholds()
    {
        // 0.84 < 0.85 strict, but both clear 0.80 soft.
        var v = AssetReuseEngine.Decide(Req(), new[] { C("a", 1.00, 0.84) });
        v.Decision.Should().Be(AssetReuseDecision.SoftReuse);
    }

    [Fact]
    public void Regenerate_WhenCandidateBelowEvenSoftThresholds()
    {
        // 0.79 < 0.80 soft floor → not even SoftReuse → regenerate.
        // Locks the soft tier's lower bound.
        var v = AssetReuseEngine.Decide(Req(), new[] { C("a", 0.79, 1.00) });
        v.Decision.Should().Be(AssetReuseDecision.Regenerate);
    }

    [Fact]
    public void Reuse_AtExactThresholdBoundary_IsAccepted_ClosedInterval()
    {
        // Architecture review uses ≥ (not >). Lock the boundary explicitly.
        var v = AssetReuseEngine.Decide(Req(), new[] { C("a", 0.92, 0.85) });
        v.Decision.Should().Be(AssetReuseDecision.Reuse);
    }

    [Fact]
    public void Reuse_PicksHighestCombinedScore_WhenMultipleCandidatesQualify()
    {
        // Equal-weight blend: a=(0.95+0.85)/2 = 0.90, b=(0.93+0.95)/2 = 0.94.
        // Engine must pick b despite a having higher similarity.
        var v = AssetReuseEngine.Decide(Req(),
            new[] { C("a", 0.95, 0.85), C("b", 0.93, 0.95) });

        v.Decision.Should().Be(AssetReuseDecision.Reuse);
        v.Chosen!.AssetId.Should().Be("b");
    }

    [Fact]
    public void Reuse_PrefersPrimaryOverLibrary_WhenBothQualify()
    {
        // Library candidate exists and would pass relaxed bar, but a primary
        // cleared the strict thresholds — primary wins to avoid drifting
        // toward the curated-but-generic library when fresh content is fine.
        var v = AssetReuseEngine.Decide(Req(),
            new[]
            {
                C("primary",  0.93, 0.86),                        // primary, qualifies
                C("library",  0.99, 0.99, library: true),         // library, would also qualify
            });

        v.Decision.Should().Be(AssetReuseDecision.Reuse);
        v.Chosen!.AssetId.Should().Be("primary");
    }

    [Fact]
    public void FallbackToLibrary_WhenNoPrimaryQualifies_EvenAtSoftTier_ButLibraryClearsRelaxedBar()
    {
        // No primary clears even soft thresholds (0.79 sim < 0.80 soft floor).
        // Library candidate at 0.93 still passes its strict-similarity gate.
        var v = AssetReuseEngine.Decide(Req(),
            new[]
            {
                C("p1", 0.79, 0.99),                              // similarity below soft floor
                C("p2", 0.99, 0.79),                              // suitability below soft floor
                C("lib", 0.93, 0.50, library: true),              // library: passes relaxed bar
            });

        v.Decision.Should().Be(AssetReuseDecision.FallbackToLibrary);
        v.Chosen!.AssetId.Should().Be("lib");
    }

    [Fact]
    public void SoftReuse_PreferredOverLibrary_WhenSoftPrimaryExistsAndLibraryAlsoQualifies()
    {
        // Soft primary at 0.85/0.85 vs library at 0.99/0.99. The cascade
        // ordering says: any qualifying primary (strict OR soft) beats library.
        // This avoids drift toward generic curated content even when the
        // library has a "perfect" hit.
        var v = AssetReuseEngine.Decide(Req(),
            new[]
            {
                C("primary", 0.85, 0.85),                         // soft tier, qualifies
                C("library", 0.99, 0.99, library: true),          // library, would also qualify
            });

        v.Decision.Should().Be(AssetReuseDecision.SoftReuse);
        v.Chosen!.AssetId.Should().Be("primary");
    }

    [Fact]
    public void FallbackToLibrary_NotChosen_WhenLibraryFailsSimilarity()
    {
        // Library still has to clear similarity threshold — pure-junk library
        // hits should NOT be served as fallback. Caller falls through to regen.
        var v = AssetReuseEngine.Decide(Req(),
            new[] { C("lib", 0.50, 0.99, library: true) });

        v.Decision.Should().Be(AssetReuseDecision.Regenerate);
    }

    [Fact]
    public void Regenerate_WhenNoCandidatesAtAll()
    {
        var v = AssetReuseEngine.Decide(Req(), Array.Empty<AssetCandidate>());

        v.Decision.Should().Be(AssetReuseDecision.Regenerate);
        v.Chosen.Should().BeNull();
        v.Reason.Should().Contain("attempt 1/3");
    }

    [Fact]
    public void Regenerate_AttemptCounter_IsReportedAsCurrentPlusOne()
    {
        // Caller passes RegenerationAttempts=N (already-tried-N-times). The
        // verdict reason advertises the upcoming attempt as N+1/Max so the
        // operator UI says "attempt 2/3" not "attempt 1/3" after one retry.
        var v = AssetReuseEngine.Decide(Req(attempts: 1), Array.Empty<AssetCandidate>());

        v.Decision.Should().Be(AssetReuseDecision.Regenerate);
        v.Reason.Should().Contain("attempt 2/3");
    }

    [Fact]
    public void Block_WhenRetryBudgetExhausted()
    {
        // After 3 failed regenerations and still no candidate, hard-gate.
        var v = AssetReuseEngine.Decide(Req(attempts: 3, max: 3), Array.Empty<AssetCandidate>());

        v.Decision.Should().Be(AssetReuseDecision.Block);
        v.Reason.Should().Contain("budget exhausted");
    }

    [Fact]
    public void CustomThresholds_AreHonoured_PerSlot()
    {
        // Hero scenes can demand tighter strict AND soft bars. A 0.94/0.92
        // candidate must fail BOTH for hero (where we tightened soft to 0.95/0.93)
        // even though the same candidate would pass default soft (0.80/0.80).
        var hero = new AssetRequirement(
            SlotId: "hero.bg", Kind: "background",
            MinSimilarity: 0.98, MinSuitability: 0.95,
            MinSoftSimilarity: 0.95, MinSoftSuitability: 0.93);

        var v = AssetReuseEngine.Decide(hero, new[] { C("a", 0.94, 0.92) });
        v.Decision.Should().Be(AssetReuseDecision.Regenerate);
    }

    [Fact]
    public void LibraryDriftPenalty_ReducesChosenCombinedScore_ForLibraryFallback()
    {
        // Architecture review §"Library Drift Bias": -0.05 is subtracted from
        // a library candidate's combined score so downstream cost analysis
        // (ETA Engine etc.) sees that library hits are slightly less custom-fit.
        // Candidate at sim=0.95, suit=0.95 → raw combined = 0.95.
        // Library-penalised → 0.95 - 0.05 = 0.90.
        var v = AssetReuseEngine.Decide(Req(),
            new[] { C("lib", 0.95, 0.95, library: true) });

        v.Decision.Should().Be(AssetReuseDecision.FallbackToLibrary);
        v.ChosenCombinedScore.Should().BeApproximately(0.90, 1e-9);
    }

    [Fact]
    public void LibraryDriftPenalty_ConstantMatchesArchitectureReview()
    {
        // Pin the actual constant so the next reviewer sees -0.05 verbatim.
        AssetReuseEngine.LibraryDriftPenalty.Should().Be(0.05);
    }

    [Fact]
    public void SoftReuseDefaults_MatchArchitectureReview()
    {
        // Pin the soft-tier constants so any future relaxation/tightening is
        // a deliberate review-tracked change, not a silent drift.
        AssetReuseEngine.DefaultMinSoftSimilarity.Should().Be(0.80);
        AssetReuseEngine.DefaultMinSoftSuitability.Should().Be(0.80);
    }

    // ─── Job-level rollup hard gate ──────────────────────────────────────

    [Fact]
    public void Rollup_IsReadyToRender_OnlyWhenEverySlotIsReuseOrSoftReuseOrFallback()
    {
        var v1 = AssetReuseEngine.Decide(Req(), new[] { C("a", 0.95, 0.90) });          // Reuse
        var v2 = AssetReuseEngine.Decide(Req(),
            new[] { C("p", 0.79, 0.50), C("lib", 0.95, 0.99, library: true) });          // FallbackToLibrary
        var v3 = AssetReuseEngine.Decide(Req(), new[] { C("c", 0.85, 0.85) });          // SoftReuse

        var ready = AssetReuseEngine.Rollup(new[] { v1, v2, v3 });

        ready.IsReadyToRender.Should().BeTrue("Reuse + SoftReuse + FallbackToLibrary all count as 'have-an-asset'");
        ready.ReuseCount.Should().Be(1);
        ready.SoftReuseCount.Should().Be(1);
        ready.FallbackCount.Should().Be(1);
        ready.RegenerateCount.Should().Be(0);
        ready.BlockedCount.Should().Be(0);
    }

    [Fact]
    public void Rollup_OneRegenerateSlot_BlocksTheHardGate()
    {
        var v1 = AssetReuseEngine.Decide(Req(), new[] { C("a", 0.95, 0.90) });          // Reuse
        var v2 = AssetReuseEngine.Decide(Req(), Array.Empty<AssetCandidate>());          // Regenerate

        var ready = AssetReuseEngine.Rollup(new[] { v1, v2 });

        ready.IsReadyToRender.Should().BeFalse(
            "rendering MUST NOT start while any slot still needs regeneration — architecture review hard gate");
        ready.RegenerateCount.Should().Be(1);
    }

    [Fact]
    public void Rollup_OneBlockedSlot_BlocksTheHardGate()
    {
        var v1 = AssetReuseEngine.Decide(Req(), new[] { C("a", 0.95, 0.90) });          // Reuse
        var v2 = AssetReuseEngine.Decide(Req(attempts: 3), Array.Empty<AssetCandidate>()); // Block

        var ready = AssetReuseEngine.Rollup(new[] { v1, v2 });

        ready.IsReadyToRender.Should().BeFalse();
        ready.BlockedCount.Should().Be(1);
    }

    [Fact]
    public void Rollup_EmptyVerdictList_IsNotReady_NoFalsePositiveOnEmptyJob()
    {
        // A job with zero asset requirements is suspicious — must NOT
        // return ready=true (would let render dispatcher run on a script
        // whose asset planner hasn't completed yet).
        var ready = AssetReuseEngine.Rollup(Array.Empty<AssetReuseVerdict>());

        ready.IsReadyToRender.Should().BeFalse();
        ready.TotalSlotCount.Should().Be(0);
    }

    [Fact]
    public void Rollup_VerdictsAreReturnedInOrder_NotReshuffled()
    {
        // UI binds to the ordered list to render the per-slot status row.
        var v1 = AssetReuseEngine.Decide(Req() with { SlotId = "s1" }, new[] { C("a", 0.95, 0.90) });
        var v2 = AssetReuseEngine.Decide(Req() with { SlotId = "s2" }, Array.Empty<AssetCandidate>());
        var v3 = AssetReuseEngine.Decide(Req() with { SlotId = "s3" }, new[] { C("c", 0.93, 0.88) });

        var ready = AssetReuseEngine.Rollup(new[] { v1, v2, v3 });

        ready.Verdicts.Select(v => v.Requirement.SlotId).Should().Equal("s1", "s2", "s3");
    }

    [Fact]
    public void Determinism_RepeatedDecisionWithSameInputs_ProducesIdenticalVerdict()
    {
        // Decision feeds into the operator UI live; jitter would cause the
        // "approve" button to flicker. Pure determinism contract.
        var candidates = new[] { C("a", 0.95, 0.90), C("b", 0.93, 0.95) };

        var v1 = AssetReuseEngine.Decide(Req(), candidates);
        var v2 = AssetReuseEngine.Decide(Req(), candidates);

        v2.Decision.Should().Be(v1.Decision);
        v2.Chosen!.AssetId.Should().Be(v1.Chosen!.AssetId);
        v2.ChosenCombinedScore.Should().Be(v1.ChosenCombinedScore);
    }
}
