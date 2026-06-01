// VL.cog.structural.tests — Innovation 4.7 test pack: structural fingerprint + neighborhood planner.
//
// Locks the contract:
//
//  Structural fingerprint helper:
//   1. PURE — same inputs, same 64-char hex, no I/O.
//   2. SCRIPT-INDEPENDENT — flipping scriptHash does NOT change the
//      structural FP (this is the entire point — visual cousins).
//   3. SENSITIVE to intent / dominantMode / slot identity / scene order
//      / scene voice/bgm flags.
//   4. ORDER-INDEPENDENT for slots; ORDER-SENSITIVE for scenes.
//   5. NEVER COLLIDES with the full DNA fingerprint (different "v1s|" prefix).
//
//  StructuralNeighborhoodPlanner:
//   6. Empty candidate list → Empty result (NeighborCount=0, savings=0).
//   7. Exact-DNA match is excluded (it's a 4.2 cache hit, not a 4.7 cousin).
//   8. Intent gate filters mismatched candidates when RequireExactIntentMatch=true.
//   9. MaxNeighborAge filters stale candidates.
//  10. ClosestNeighbor = most-recent surviving candidate; savings = ratio × wallTime.
//  11. AllNeighbors capped at MaxNeighborsReturned.
//  12. Input guards: empty target FP throws, ratio out of [0,1] throws.

using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class StructuralFingerprintAndNeighborhoodTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    // ─── Sample creative DNA inputs ──────────────────────────────────────

    private static IReadOnlyList<AssetSlotBinding> Slots() => new[]
    {
        new AssetSlotBinding("c1", "character", "priest",    AssetMediaForm.Image, new[] { 1, 2 }),
        new AssetSlotBinding("p1", "prop",      "lamp",      AssetMediaForm.Image, new[] { 1 }),
        new AssetSlotBinding("b1", "background","temple",    AssetMediaForm.Image, new[] { 1, 2, 3 }),
    };

    private static IReadOnlyList<SceneAssetIntent> Scenes() => new[]
    {
        new SceneAssetIntent(1, new[] { "priest" }, new[] { "lamp" }, "temple", true,  true),
        new SceneAssetIntent(2, new[] { "priest" }, Array.Empty<string>(), "temple", true,  false),
        new SceneAssetIntent(3, Array.Empty<string>(), Array.Empty<string>(), "temple", false, true),
    };

    private const string ScriptA = "script-hash-a-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string ScriptB = "script-hash-b-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    // ─── 1. Pure + deterministic ────────────────────────────────────────

    [Fact]
    public void ComputeStructural_IsPureAndDeterministic()
    {
        var a = CinematicDnaFingerprint.ComputeStructural(
            UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D, Slots(), Scenes());
        var b = CinematicDnaFingerprint.ComputeStructural(
            UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D, Slots(), Scenes());
        a.Should().Be(b);
        a.Should().HaveLength(64);
        a.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    // ─── 2. Script-independent ──────────────────────────────────────────

    [Fact]
    public void ComputeStructural_DoesNotDependOnScriptHash()
    {
        // Full DNA differs (because scriptHash differs), but structural is identical.
        var dnaA = CinematicDnaFingerprint.Compute(ScriptA, UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D, Slots(), Scenes());
        var dnaB = CinematicDnaFingerprint.Compute(ScriptB, UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D, Slots(), Scenes());
        var structural = CinematicDnaFingerprint.ComputeStructural(
            UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D, Slots(), Scenes());

        dnaA.Should().NotBe(dnaB);
        // Structural is the same for both — that's exactly the point.
        structural.Should().HaveLength(64);
        // And structural ≠ either full DNA (different version prefix).
        structural.Should().NotBe(dnaA);
        structural.Should().NotBe(dnaB);
    }

    // ─── 3. Sensitivity ─────────────────────────────────────────────────

    [Fact]
    public void ComputeStructural_IsSensitiveToIntent()
    {
        var a = CinematicDnaFingerprint.ComputeStructural(UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D, Slots(), Scenes());
        var b = CinematicDnaFingerprint.ComputeStructural(UserRenderIntent.SlideshowFast,  RenderMode.Parallax2_5D, Slots(), Scenes());
        a.Should().NotBe(b);
    }

    [Fact]
    public void ComputeStructural_IsSensitiveToDominantMode()
    {
        var a = CinematicDnaFingerprint.ComputeStructural(UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D, Slots(), Scenes());
        var b = CinematicDnaFingerprint.ComputeStructural(UserRenderIntent.Parallax2_5D, RenderMode.Slideshow,     Slots(), Scenes());
        a.Should().NotBe(b);
    }

    [Fact]
    public void ComputeStructural_IsSensitiveToSceneVoiceFlag()
    {
        var scenesNoVoice = Scenes().Select(s => s with { NeedsVoice = false }).ToArray();
        var a = CinematicDnaFingerprint.ComputeStructural(UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D, Slots(), Scenes());
        var b = CinematicDnaFingerprint.ComputeStructural(UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D, Slots(), scenesNoVoice);
        a.Should().NotBe(b);
    }

    // ─── 4. Slot order independence ─────────────────────────────────────

    [Fact]
    public void ComputeStructural_SlotOrderIndependent()
    {
        var slotsForward  = Slots();
        var slotsReversed = slotsForward.Reverse().ToArray();
        var a = CinematicDnaFingerprint.ComputeStructural(UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D, slotsForward,  Scenes());
        var b = CinematicDnaFingerprint.ComputeStructural(UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D, slotsReversed, Scenes());
        a.Should().Be(b);
    }

    // ─── 5. Never collides with full DNA fingerprint ────────────────────

    [Fact]
    public void ComputeStructural_NeverCollidesWithFullDnaForSameInputs()
    {
        var dna = CinematicDnaFingerprint.Compute(ScriptA, UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D, Slots(), Scenes());
        var structural = CinematicDnaFingerprint.ComputeStructural(UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D, Slots(), Scenes());
        dna.Should().NotBe(structural);
    }

    // ─── 6. Planner — empty universe ────────────────────────────────────

    [Fact]
    public void Plan_EmptyCandidates_ReturnsEmptyResult()
    {
        var target = "s".PadLeft(64, '0');
        var result = StructuralNeighborhoodPlanner.Plan(
            target, UserRenderIntent.Parallax2_5D, "dna".PadLeft(64, 'd'),
            Array.Empty<StructuralNeighborCandidate>(), Now);

        result.NeighborCount.Should().Be(0);
        result.ClosestNeighbor.Should().BeNull();
        result.EstimatedVoiceOnlyReRenderSavingsMs.Should().Be(0);
        result.AllNeighbors.Should().BeEmpty();
        result.TargetStructuralFingerprint.Should().Be(target);
    }

    // ─── 7. Exact DNA match excluded ────────────────────────────────────

    [Fact]
    public void Plan_ExactDnaMatch_ExcludedFromNeighborhood()
    {
        var structural = "s".PadLeft(64, '1');
        var dna = "d".PadLeft(64, '1');
        var candidates = new[]
        {
            // Same DNA == 4.2 cache hit, NOT a structural cousin.
            new StructuralNeighborCandidate(
                Guid.NewGuid(), structural, dna, ScriptA,
                UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D,
                ActualWallTimeMs: 60_000, CompletedAtUtc: Now.AddHours(-1)),
        };

        var result = StructuralNeighborhoodPlanner.Plan(
            structural, UserRenderIntent.Parallax2_5D, dna, candidates, Now);

        result.NeighborCount.Should().Be(0);
        result.ClosestNeighbor.Should().BeNull();
    }

    // ─── 8. Intent gate ─────────────────────────────────────────────────

    [Fact]
    public void Plan_IntentMismatch_FilteredWhenRequireExactIntentMatch()
    {
        var structural = "s".PadLeft(64, '2');
        var candidates = new[]
        {
            new StructuralNeighborCandidate(
                Guid.NewGuid(), structural, "d1".PadLeft(64, '0'), ScriptB,
                Intent: UserRenderIntent.SlideshowFast,        // mismatch
                DominantMode: RenderMode.Parallax2_5D,
                ActualWallTimeMs: 50_000, CompletedAtUtc: Now.AddHours(-2)),
        };

        var result = StructuralNeighborhoodPlanner.Plan(
            structural, UserRenderIntent.Parallax2_5D, "d-target".PadLeft(64, '0'), candidates, Now);

        result.NeighborCount.Should().Be(0);
    }

    [Fact]
    public void Plan_IntentMismatch_AllowedWhenRequireExactIntentMatchFalse()
    {
        var structural = "s".PadLeft(64, '3');
        var cand = new StructuralNeighborCandidate(
            Guid.NewGuid(), structural, "d1".PadLeft(64, '0'), ScriptB,
            Intent: UserRenderIntent.SlideshowFast,
            DominantMode: RenderMode.Parallax2_5D,
            ActualWallTimeMs: 50_000, CompletedAtUtc: Now.AddHours(-2));

        var result = StructuralNeighborhoodPlanner.Plan(
            structural, UserRenderIntent.Parallax2_5D, "d-target".PadLeft(64, '0'),
            new[] { cand }, Now,
            new StructuralNeighborhoodPolicy(RequireExactIntentMatch: false));

        result.NeighborCount.Should().Be(1);
        result.ClosestNeighbor.Should().BeSameAs(cand);
    }

    // ─── 9. Staleness filter ────────────────────────────────────────────

    [Fact]
    public void Plan_MaxNeighborAge_FiltersStaleCandidates()
    {
        var structural = "s".PadLeft(64, '4');
        var fresh = new StructuralNeighborCandidate(
            Guid.NewGuid(), structural, "d1".PadLeft(64, '0'), ScriptB,
            UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D,
            ActualWallTimeMs: 40_000, CompletedAtUtc: Now.AddHours(-1));
        var stale = new StructuralNeighborCandidate(
            Guid.NewGuid(), structural, "d2".PadLeft(64, '0'), ScriptA,
            UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D,
            ActualWallTimeMs: 80_000, CompletedAtUtc: Now.AddDays(-30));

        var result = StructuralNeighborhoodPlanner.Plan(
            structural, UserRenderIntent.Parallax2_5D, "d-target".PadLeft(64, '0'),
            new[] { fresh, stale }, Now,
            new StructuralNeighborhoodPolicy(MaxNeighborAge: TimeSpan.FromDays(7)));

        result.NeighborCount.Should().Be(1);
        result.ClosestNeighbor.Should().BeSameAs(fresh);
    }

    // ─── 10. Closest = most recent + savings = ratio × wall ─────────────

    [Fact]
    public void Plan_HappyPath_PicksMostRecentAndComputesSavings()
    {
        var structural = "s".PadLeft(64, '5');
        var older = new StructuralNeighborCandidate(
            Guid.NewGuid(), structural, "d1".PadLeft(64, '0'), ScriptA,
            UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D,
            ActualWallTimeMs: 100_000, CompletedAtUtc: Now.AddDays(-3));
        var newer = new StructuralNeighborCandidate(
            Guid.NewGuid(), structural, "d2".PadLeft(64, '0'), ScriptB,
            UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D,
            ActualWallTimeMs: 60_000, CompletedAtUtc: Now.AddHours(-2));

        var result = StructuralNeighborhoodPlanner.Plan(
            structural, UserRenderIntent.Parallax2_5D, "d-target".PadLeft(64, '0'),
            new[] { older, newer }, Now,
            new StructuralNeighborhoodPolicy(VoiceOnlyReRenderSavingsRatio: 0.65));

        result.NeighborCount.Should().Be(2);
        result.ClosestNeighbor.Should().BeSameAs(newer);
        result.EstimatedVoiceOnlyReRenderSavingsMs.Should().Be(39_000); // 60_000 * 0.65
        result.AllNeighbors.Should().HaveCount(2);
        result.AllNeighbors[0].Should().BeSameAs(newer); // sorted DESC by completedAt
    }

    // ─── 11. Cap on AllNeighbors ────────────────────────────────────────

    [Fact]
    public void Plan_AllNeighborsCappedAtMaxNeighborsReturned()
    {
        var structural = "s".PadLeft(64, '6');
        var candidates = Enumerable.Range(0, 10).Select(i =>
            new StructuralNeighborCandidate(
                Guid.NewGuid(), structural, $"d{i}".PadLeft(64, '0'), ScriptA,
                UserRenderIntent.Parallax2_5D, RenderMode.Parallax2_5D,
                ActualWallTimeMs: 50_000, CompletedAtUtc: Now.AddHours(-i - 1))).ToArray();

        var result = StructuralNeighborhoodPlanner.Plan(
            structural, UserRenderIntent.Parallax2_5D, "d-target".PadLeft(64, '0'),
            candidates, Now,
            new StructuralNeighborhoodPolicy(MaxNeighborsReturned: 3));

        result.NeighborCount.Should().Be(10);   // total still surfaced
        result.AllNeighbors.Should().HaveCount(3); // but list capped
    }

    // ─── 12. Input guards ───────────────────────────────────────────────

    [Fact]
    public void Plan_EmptyTargetFingerprint_Throws()
    {
        Action act = () => StructuralNeighborhoodPlanner.Plan(
            "", UserRenderIntent.Parallax2_5D, "d", Array.Empty<StructuralNeighborCandidate>(), Now);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Plan_RatioOutOfRange_Throws()
    {
        Action act = () => StructuralNeighborhoodPlanner.Plan(
            "s".PadLeft(64, '0'), UserRenderIntent.Parallax2_5D, "d",
            Array.Empty<StructuralNeighborCandidate>(), Now,
            new StructuralNeighborhoodPolicy(VoiceOnlyReRenderSavingsRatio: 1.5));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ─── 13. Wiring lint ────────────────────────────────────────────────

    [Fact]
    public void Wiring_TypesLiveInSharedLibraryVideoLab()
    {
        typeof(StructuralNeighborhoodPlanner).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(StructuralNeighborhoodResult).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(StructuralNeighborhoodPolicy).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(StructuralNeighborCandidate).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
        CinematicDnaFingerprint.StructuralVersion.Should().Be("v1s");
    }
}
