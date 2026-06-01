// Bharat Cinema OS · Tier 6.13 — SIL SoulRhythm engine lock.
// Env: RUN_TIER6_13_SIL_SOUL_RHYTHM_LOCK=1
// Ns: cinema.sil.engine.soul-rhythm
// Engine #4 of 6 SIL engines (bridges to Tier 6.8 RagaCatalogue).

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Bse.V1.Raga;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.NarrativeKernel.V1;
using SharedLibrary.Intelligence.Sil.V1;
using SharedLibrary.Intelligence.Sil.V1.Engines.SoulRhythm;
using Xunit;

namespace StackDiscipline.Tier613SilSoulRhythmLockGate;

public sealed class Tier613SilSoulRhythmLockGate
{
    private const string Ns = "cinema.sil.engine.soul-rhythm";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_13_SIL_SOUL_RHYTHM_LOCK") == "1";

    private static RagaCatalogue SignedCatalogue() =>
        RagaCatalogueSigner.MintLocked(D, E, N);

    private static RenderBeatDirective Directive() =>
        RenderBeatDirectiveSigner.Mint(
            beatIndex: 7,
            archetype: StoryArchetype.Sacrifice,
            requiredRasas:   new[] { EmotionFieldId.Karuna, EmotionFieldId.Vira, EmotionFieldId.Adbhuta },
            prohibitedRasas: new[] { EmotionFieldId.Hasya },
            constraintTokens: new[] { "telugu-devotional" },
            d: D, eExp: E, n: N);

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Ns_Pinned() => SoulRhythmEngine.Ns.Should().Be(Ns);
    [Fact] public void Engine_Ordinal_Reserved_Four() =>
        ((int)SilEngineId.SoulRhythm).Should().Be(4);
    [Fact] public void Affinity_Bounds_Pinned()
    {
        SoulRhythmEngine.AffinityFloor.Should().Be(0.30);
        SoulRhythmEngine.AffinityFull.Should().Be(1.00);
    }
    [Fact] public void Mood_Rasa_Affinity_Table_Pinned()
    {
        // canonical pairs
        SoulRhythmEngine.MoodRasaAffinity(RagaMoodFamily.Bhakti, EmotionFieldId.Karuna)
            .Should().Be(1.00);
        SoulRhythmEngine.MoodRasaAffinity(RagaMoodFamily.Veera, EmotionFieldId.Vira)
            .Should().Be(1.00);
        SoulRhythmEngine.MoodRasaAffinity(RagaMoodFamily.Adbhuta, EmotionFieldId.Adbhuta)
            .Should().Be(1.00);
        // off-affinity
        SoulRhythmEngine.MoodRasaAffinity(RagaMoodFamily.Bhakti, EmotionFieldId.Hasya)
            .Should().Be(0.30);
        SoulRhythmEngine.MoodRasaAffinity(RagaMoodFamily.Veera, EmotionFieldId.Shringara)
            .Should().Be(0.30);
    }

    // ── env-gated facts ──────────────────────────────────────────────
    [Fact] public void Compose_Round_Trip_Verifies()
    {
        if (!Active) return;
        var cat = SignedCatalogue();
        var d = Directive();
        var ep = SoulRhythmEngine.Compose(d, NativityLane.N01Telugu, cat, "kurukshetra", 6, D, E, N);
        SilEngineProposalSigner.Verify(ep, E, N).Should().BeTrue();
        ep.Engine.Should().Be(SilEngineId.SoulRhythm);
        ep.EngineOrdinal.Should().Be(4);
        ep.Ns.Should().Be(Ns);
    }

    [Fact] public void RankedShots_Equal_DistinctRequiredRasaCount()
    {
        if (!Active) return;
        var cat = SignedCatalogue();
        var d = Directive();
        var ep = SoulRhythmEngine.Compose(d, NativityLane.N01Telugu, cat, "loc", 0, D, E, N);
        ep.RankedProposals.Count.Should().Be(3);
    }

    [Fact] public void Scores_Monotone_NonIncreasing()
    {
        if (!Active) return;
        var cat = SignedCatalogue();
        var d = Directive();
        var ep = SoulRhythmEngine.Compose(d, NativityLane.N01Telugu, cat, "loc", 0, D, E, N);
        for (int i = 1; i < ep.RankedProposals.Count; i++)
            ep.RankedProposals[i].Score.Should().BeLessThanOrEqualTo(ep.RankedProposals[i - 1].Score);
    }

    [Fact] public void Determinism_Byte_Identical_Replay()
    {
        if (!Active) return;
        var cat = SignedCatalogue();
        var d = Directive();
        var a = SoulRhythmEngine.Compose(d, NativityLane.N03Tamil, cat, "loc", 12, D, E, N);
        var b = SoulRhythmEngine.Compose(d, NativityLane.N03Tamil, cat, "loc", 12, D, E, N);
        a.ProposalHashBlake2b.Should().Be(b.ProposalHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Different_Lane_Different_Proposal()
    {
        if (!Active) return;
        var cat = SignedCatalogue();
        var d = Directive();
        // N01 Telugu Mohanam (Bhakti, 5 tones) vs N02 Hindi Yaman (Shringara, 7 tones)
        var n01 = SoulRhythmEngine.Compose(d, NativityLane.N01Telugu, cat, "loc", 0, D, E, N);
        var n02 = SoulRhythmEngine.Compose(d, NativityLane.N02Hindi,  cat, "loc", 0, D, E, N);
        n01.ProposalHashBlake2b.Should().NotBe(n02.ProposalHashBlake2b);
    }

    [Fact] public void Telugu_Bhakti_Pulls_Karuna_To_Top()
    {
        if (!Active) return;
        // N01 Telugu Mohanam: Bhakti mood. Karuna is high-affinity (1.0);
        // Vira (Veera-affinity) and Adbhuta drop to 0.30 floor.
        var cat = SignedCatalogue();
        var d = Directive();
        var ep = SoulRhythmEngine.Compose(d, NativityLane.N01Telugu, cat, "loc", 0, D, E, N);
        ep.RankedProposals[0].DominantRasa.Should().Be(EmotionFieldId.Karuna);
    }

    [Fact] public void Punjabi_Adbhuta_Pulls_Adbhuta_And_Vira_To_Top()
    {
        if (!Active) return;
        // N09 Punjabi Pahadi: Adbhuta mood. Adbhuta + Vira both at 1.0
        // (Karuna drops to 0.30).
        var cat = SignedCatalogue();
        var d = Directive();
        var ep = SoulRhythmEngine.Compose(d, NativityLane.N09Punjabi, cat, "loc", 0, D, E, N);
        // Top two should be Adbhuta or Vira (both 1.0 affinity).
        var topRasas = new[] { ep.RankedProposals[0].DominantRasa, ep.RankedProposals[1].DominantRasa };
        topRasas.Should().Contain(EmotionFieldId.Adbhuta);
        topRasas.Should().Contain(EmotionFieldId.Vira);
        // Karuna falls to last (lowest affinity).
        ep.RankedProposals[^1].DominantRasa.Should().Be(EmotionFieldId.Karuna);
    }

    [Fact] public void Counterfactual_Present_With_Prohibited()
    {
        if (!Active) return;
        var cat = SignedCatalogue();
        var d = Directive();
        var ep = SoulRhythmEngine.Compose(d, NativityLane.N01Telugu, cat, "loc", 0, D, E, N);
        ep.Counterfactual.Should().NotBeNull();
        ep.Counterfactual!.DominantRasa.Should().Be(EmotionFieldId.Hasya);
        ep.Counterfactual.Score.Should().Be(0.0);
    }

    [Fact] public void Engine_ReasonTrace_AtLeast3_All_NsPrefixed()
    {
        if (!Active) return;
        var cat = SignedCatalogue();
        var d = Directive();
        var ep = SoulRhythmEngine.Compose(d, NativityLane.N01Telugu, cat, "loc", 0, D, E, N);
        ep.ReasonTrace.Count.Should().BeGreaterThanOrEqualTo(3);
        foreach (var entry in ep.ReasonTrace) entry.Should().StartWith(Ns + "/");
        foreach (var s in ep.RankedProposals)
        {
            s.ReasonTrace.Count.Should().BeGreaterThanOrEqualTo(3);
            foreach (var entry in s.ReasonTrace) entry.Should().StartWith(Ns + "/");
        }
    }

    [Fact] public void Unverified_Catalogue_FailClosed()
    {
        if (!Active) return;
        var cat = SignedCatalogue();
        var tampered = cat with { CatalogueHashBlake2b = new string('A', 64) };
        var d = Directive();
        Action act = () => SoulRhythmEngine.Compose(d, NativityLane.N01Telugu, tampered, "loc", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*catalogue-unverified*");
    }

    [Fact] public void Blank_Location_Refused()
    {
        if (!Active) return;
        var cat = SignedCatalogue();
        var d = Directive();
        Action act = () => SoulRhythmEngine.Compose(d, NativityLane.N01Telugu, cat, " ", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*location-blank*");
    }

    [Fact] public void Tod_OutOfRange_Refused()
    {
        if (!Active) return;
        var cat = SignedCatalogue();
        var d = Directive();
        Action act = () => SoulRhythmEngine.Compose(d, NativityLane.N01Telugu, cat, "loc", 24, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*tod-ordinal-oor*");
    }

    [Fact] public void Empty_Required_Refused()
    {
        if (!Active) return;
        var cat = SignedCatalogue();
        var d = RenderBeatDirectiveSigner.Mint(
            1, StoryArchetype.Comedy,
            Array.Empty<EmotionFieldId>(), Array.Empty<EmotionFieldId>(),
            new[] { "x" }, D, E, N);
        Action act = () => SoulRhythmEngine.Compose(d, NativityLane.N01Telugu, cat, "loc", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*no-required-rasa*");
    }

    [Fact] public void All_17_Lanes_Composable()
    {
        if (!Active) return;
        var cat = SignedCatalogue();
        var d = Directive();
        foreach (var lane in Enum.GetValues<NativityLane>())
        {
            var ep = SoulRhythmEngine.Compose(d, lane, cat, "loc", 0, D, E, N);
            SilEngineProposalSigner.Verify(ep, E, N).Should().BeTrue();
        }
    }

    [Fact] public void Engine_Distinct_From_All_Prior_By_Ordinal()
    {
        if (!Active) return;
        ((int)SilEngineId.EmotionalTopology).Should().Be(1);
        ((int)SilEngineId.AttentionPhysics).Should().Be(2);
        ((int)SilEngineId.SymbolicVfxLanguage).Should().Be(3);
        ((int)SilEngineId.SoulRhythm).Should().Be(4);
    }
}
