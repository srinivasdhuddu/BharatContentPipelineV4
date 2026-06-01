// VL.cog.reuse.mode — Functional facts for ModeAwareAssetRequirementFactory.
//
// Locks the mode × kind threshold matrix and the composition through the
// existing AssetReuseEngine (which is intentionally untouched).

using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class ModeAwareAssetRequirementFactoryTests
{
    // ─── Resolved thresholds: mode dimension ─────────────────────────────

    [Fact]
    public void ResolvedThresholds_BlenderTighterThanSlideshow_ForSameKind()
    {
        var slideshow = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.Slideshow, "character");
        var blender   = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.BlenderParametric, "character");

        blender.MinSimilarity.Should().BeGreaterThan(slideshow.MinSimilarity);
        blender.MinSuitability.Should().BeGreaterThan(slideshow.MinSuitability);
    }

    [Fact]
    public void ResolvedThresholds_Cinematic_MatchesEngineDefaults_ForCharacter()
    {
        // Character kind weight = 1.0 → Parallax2_5D thresholds = engine defaults.
        var t = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.Parallax2_5D, "character");

        t.MinSimilarity.Should().BeApproximately(AssetReuseEngine.DefaultMinSimilarity, 1e-9);   // 0.92
        t.MinSuitability.Should().BeApproximately(AssetReuseEngine.DefaultMinSuitability, 1e-9); // 0.85
    }

    [Fact]
    public void ResolvedThresholds_BlenderAutoDirected_HitsTightestPolicyBar()
    {
        // BlenderAutoDirected = 0.95 / 0.90 mode bar × 1.0 char weight.
        var t = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.BlenderAutoDirected, "character");

        t.MinSimilarity.Should().BeApproximately(0.95, 1e-9);
        t.MinSuitability.Should().BeApproximately(0.90, 1e-9);
    }

    // ─── Resolved thresholds: kind dimension (the bonus optimization) ────

    [Fact]
    public void ResolvedThresholds_BackgroundRelaxedVsCharacter_SameMode()
    {
        // Reviewer's bonus: bg drift less visible than character drift.
        var character  = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.BlenderParametric, "character");
        var background = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.BlenderParametric, "background");

        background.MinSimilarity.Should().BeLessThan(character.MinSimilarity);
        background.MinSuitability.Should().BeLessThan(character.MinSuitability);
    }

    [Fact]
    public void ResolvedThresholds_PropSitsBetweenCharacterAndBackground()
    {
        // Pin the kind ordering: character ≥ prop ≥ audio ≥ background.
        var ch = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.Parallax2_5D, "character").MinSimilarity;
        var pr = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.Parallax2_5D, "prop").MinSimilarity;
        var au = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.Parallax2_5D, "audio").MinSimilarity;
        var bg = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.Parallax2_5D, "background").MinSimilarity;

        ch.Should().BeGreaterThanOrEqualTo(pr);
        pr.Should().BeGreaterThanOrEqualTo(au);
        au.Should().BeGreaterThanOrEqualTo(bg);
    }

    [Fact]
    public void ResolvedThresholds_UnknownKind_DefaultsToFullModeBar()
    {
        // Safety: unknown kind must NOT secretly relax the bar.
        var unknown = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.BlenderParametric, "hologram");
        var character = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.BlenderParametric, "character");

        unknown.MinSimilarity.Should().Be(character.MinSimilarity);
    }

    [Fact]
    public void ResolvedThresholds_CaseInsensitive_KindLookup()
    {
        var lower = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.Parallax2_5D, "background");
        var upper = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.Parallax2_5D, "BACKGROUND");
        var mixed = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.Parallax2_5D, "  Background  ");

        upper.MinSimilarity.Should().Be(lower.MinSimilarity);
        mixed.MinSimilarity.Should().Be(lower.MinSimilarity);
    }

    // ─── Soft-tier invariant ─────────────────────────────────────────────

    [Fact]
    public void ResolvedThresholds_SoftNeverExceedsStrict_AllModeKindCombos()
    {
        // Engine pre-condition: MinSoftSimilarity ≤ MinSimilarity (and same
        // for suitability) MUST hold for every (mode, kind) the factory
        // produces — else AssetReuseEngine's Pass-2 logic is unsound.
        var modes = new[]
        {
            RenderMode.Slideshow, RenderMode.Parallax2_5D, RenderMode.WorldSim,
            RenderMode.CharacterAnimated, RenderMode.BlenderParametric, RenderMode.BlenderAutoDirected,
        };
        var kinds = new[] { "character", "prop", "audio", "background", "unknown" };

        foreach (var m in modes)
        foreach (var k in kinds)
        {
            var t = ModeAwareAssetRequirementFactory.ResolvedThresholds(m, k);
            t.MinSoftSimilarity.Should().BeLessThanOrEqualTo(t.MinSimilarity,
                because: $"soft sim must not exceed strict sim for ({m}, {k})");
            t.MinSoftSuitability.Should().BeLessThanOrEqualTo(t.MinSuitability,
                because: $"soft suit must not exceed strict suit for ({m}, {k})");
        }
    }

    // ─── Determinism ─────────────────────────────────────────────────────

    [Fact]
    public void ResolvedThresholds_Determinism_RepeatedCallsIdentical()
    {
        var a = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.BlenderParametric, "background");
        var b = ModeAwareAssetRequirementFactory.ResolvedThresholds(RenderMode.BlenderParametric, "background");
        a.Should().Be(b);
    }

    // ─── ForMode factory ─────────────────────────────────────────────────

    [Fact]
    public void ForMode_PopulatesSlotIdAndKind_AndAppliesResolvedThresholds()
    {
        var req = ModeAwareAssetRequirementFactory.ForMode("hero-1", "character", RenderMode.BlenderAutoDirected);

        req.SlotId.Should().Be("hero-1");
        req.Kind.Should().Be("character");
        req.MinSimilarity.Should().BeApproximately(0.95, 1e-9);
        req.MinSuitability.Should().BeApproximately(0.90, 1e-9);
        req.MaxRegenerationAttempts.Should().Be(3); // default fall-through
    }

    [Fact]
    public void ForMode_RegenerationAttempts_PassedThrough()
    {
        var req = ModeAwareAssetRequirementFactory.ForMode(
            "bg-1", "background", RenderMode.Slideshow,
            regenerationAttempts: 2, maxRegenerationAttempts: 5);

        req.RegenerationAttempts.Should().Be(2);
        req.MaxRegenerationAttempts.Should().Be(5);
    }

    [Fact]
    public void ForMode_NullOrEmpty_SlotOrKind_Throws()
    {
        var ex1 = Record.Exception(() =>
            ModeAwareAssetRequirementFactory.ForMode("", "character", RenderMode.Parallax2_5D));
        var ex2 = Record.Exception(() =>
            ModeAwareAssetRequirementFactory.ForMode("s", "  ", RenderMode.Parallax2_5D));

        ex1.Should().BeOfType<System.ArgumentException>();
        ex2.Should().BeOfType<System.ArgumentException>();
    }

    // ─── End-to-end: factory → AssetReuseEngine ──────────────────────────

    [Fact]
    public void Composition_BlenderHeroRejects_WhatSlideshowDraftWouldAccept()
    {
        // The same candidate (similarity=0.88, suitability=0.83) should:
        //   - REUSE for a Slideshow background slot (relaxed bar)
        //   - REGENERATE for a Blender character slot (strict bar)
        // This is the entire point of mode-awareness — locked in one fact.
        var candidate = new[] { new AssetCandidate("c1", 0.88, 0.83, IsLibraryFallback: false) };

        var slideshowBg = ModeAwareAssetRequirementFactory.ForMode("bg-1", "background", RenderMode.Slideshow);
        var blenderChar = ModeAwareAssetRequirementFactory.ForMode("char-1", "character", RenderMode.BlenderAutoDirected);

        var slideshowVerdict = AssetReuseEngine.Decide(slideshowBg, candidate);
        var blenderVerdict   = AssetReuseEngine.Decide(blenderChar, candidate);

        slideshowVerdict.Decision.Should().Be(AssetReuseDecision.Reuse,
            because: "0.88/0.83 clears Slideshow×background bar (~0.78/0.72)");
        blenderVerdict.Decision.Should().NotBe(AssetReuseDecision.Reuse,
            because: "0.88/0.83 fails Blender×character bar (0.95/0.90)");
    }

    [Fact]
    public void Composition_BlenderBackground_AcceptsWhatBlenderCharacterRejects()
    {
        // The kind-weighting bonus in action within the SAME mode.
        // candidate at 0.90/0.86 — should pass Blender×background (relaxed
        // by 0.92 weight: ~0.874/0.828) but fail Blender×character (full
        // 0.95/0.90 bar).
        var candidate = new[] { new AssetCandidate("c1", 0.90, 0.86, IsLibraryFallback: false) };

        var blenderBg   = ModeAwareAssetRequirementFactory.ForMode("bg-1", "background", RenderMode.BlenderParametric);
        var blenderChar = ModeAwareAssetRequirementFactory.ForMode("char-1", "character", RenderMode.BlenderParametric);

        AssetReuseEngine.Decide(blenderBg,   candidate).Decision.Should().Be(AssetReuseDecision.Reuse);
        AssetReuseEngine.Decide(blenderChar, candidate).Decision.Should().NotBe(AssetReuseDecision.Reuse);
    }

    [Fact]
    public void Composition_SoftReuseTier_StillReachable_WhenStrictFailsButSoftPasses()
    {
        // Strict for Blender×character is 0.95/0.90; soft floor stays at
        // 0.80/0.80 (clamped). A 0.82/0.82 candidate must land in SoftReuse
        // — proves the soft tier still works after factory-resolved bars.
        var candidate = new[] { new AssetCandidate("c1", 0.82, 0.82, IsLibraryFallback: false) };
        var req = ModeAwareAssetRequirementFactory.ForMode("char-1", "character", RenderMode.BlenderAutoDirected);

        AssetReuseEngine.Decide(req, candidate).Decision.Should().Be(AssetReuseDecision.SoftReuse);
    }

    [Fact]
    public void Composition_RegenerateBudget_StillEnforced_WhenAllPassesFail()
    {
        // No candidates at all → factory-resolved requirement still goes
        // through the existing retry-budget path.
        var req = ModeAwareAssetRequirementFactory.ForMode(
            "char-1", "character", RenderMode.BlenderParametric,
            regenerationAttempts: 3, maxRegenerationAttempts: 3);

        var verdict = AssetReuseEngine.Decide(req, System.Array.Empty<AssetCandidate>());
        verdict.Decision.Should().Be(AssetReuseDecision.Block,
            because: "retry budget exhausted regardless of mode");
    }

    [Fact]
    public void Composition_RolledUpReadiness_ConsistentAcrossModes()
    {
        // Sanity end-to-end: build 3 mode-aware requirements, hand them
        // candidates that just clear each mode's strict bar, verify the
        // job rolls up as IsReadyToRender=true.
        var slideshowReq = ModeAwareAssetRequirementFactory.ForMode("s1", "background", RenderMode.Slideshow);
        var cinematicReq = ModeAwareAssetRequirementFactory.ForMode("s2", "character",  RenderMode.Parallax2_5D);
        var blenderReq   = ModeAwareAssetRequirementFactory.ForMode("s3", "character",  RenderMode.BlenderParametric);

        var slideshowCand = new[] { new AssetCandidate("a", 0.90, 0.85, false) };
        var cinematicCand = new[] { new AssetCandidate("b", 0.93, 0.86, false) };
        var blenderCand   = new[] { new AssetCandidate("c", 0.96, 0.91, false) };

        var verdicts = new[]
        {
            AssetReuseEngine.Decide(slideshowReq, slideshowCand),
            AssetReuseEngine.Decide(cinematicReq, cinematicCand),
            AssetReuseEngine.Decide(blenderReq,   blenderCand),
        };
        var readiness = AssetReuseEngine.Rollup(verdicts);

        readiness.IsReadyToRender.Should().BeTrue();
        readiness.ReuseCount.Should().Be(3);
    }
}
