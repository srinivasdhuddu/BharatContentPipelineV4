// Bharat Cinema OS · Tier 6.14 — SIL DirectorialIntelligence engine lock.
// Env: RUN_TIER6_14_SIL_DIRECTORIAL_LOCK=1
// Ns: cinema.sil.engine.directorial
// Engine #5 of 6.

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.NarrativeKernel.V1;
using SharedLibrary.Intelligence.Sil.V1;
using SharedLibrary.Intelligence.Sil.V1.Engines.DirectorialIntelligence;
using Xunit;

namespace StackDiscipline.Tier614SilDirectorialLockGate;

public sealed class Tier614SilDirectorialLockGate
{
    private const string Ns = "cinema.sil.engine.directorial";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_14_SIL_DIRECTORIAL_LOCK") == "1";

    private static RenderBeatDirective MakeDirective(
        StoryArchetype arch,
        EmotionFieldId[] required,
        EmotionFieldId[] prohibited) =>
        RenderBeatDirectiveSigner.Mint(
            beatIndex: 3,
            archetype: arch,
            requiredRasas:   required,
            prohibitedRasas: prohibited,
            constraintTokens: new[] { "tok" },
            d: D, eExp: E, n: N);

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Ns_Pinned() => DirectorialIntelligenceEngine.Ns.Should().Be(Ns);
    [Fact] public void Engine_Ordinal_Reserved_Five() =>
        ((int)SilEngineId.DirectorialIntelligence).Should().Be(5);
    [Fact] public void Weight_Tiers_Pinned()
    {
        DirectorialIntelligenceEngine.WeightPrimary.Should().Be(1.00);
        DirectorialIntelligenceEngine.WeightSecondary.Should().Be(0.60);
        DirectorialIntelligenceEngine.WeightBackground.Should().Be(0.25);
    }
    [Fact] public void Tod_Alignment_Bounds_Pinned()
    {
        DirectorialIntelligenceEngine.TodAlignmentMin.Should().Be(0.50);
        DirectorialIntelligenceEngine.TodAlignmentMax.Should().Be(1.00);
    }
    [Fact] public void Archetype_Primary_Rasa_Table_Pinned()
    {
        DirectorialIntelligenceEngine.RasaWeight(StoryArchetype.Quest, EmotionFieldId.Vira).Should().Be(1.00);
        DirectorialIntelligenceEngine.RasaWeight(StoryArchetype.Tragedy, EmotionFieldId.Karuna).Should().Be(1.00);
        DirectorialIntelligenceEngine.RasaWeight(StoryArchetype.Comedy, EmotionFieldId.Hasya).Should().Be(1.00);
        DirectorialIntelligenceEngine.RasaWeight(StoryArchetype.Revenge, EmotionFieldId.Rudra).Should().Be(1.00);
        DirectorialIntelligenceEngine.RasaWeight(StoryArchetype.Sacrifice, EmotionFieldId.Karuna).Should().Be(1.00);
        DirectorialIntelligenceEngine.RasaWeight(StoryArchetype.Sacrifice, EmotionFieldId.Vira).Should().Be(1.00);
        // background
        DirectorialIntelligenceEngine.RasaWeight(StoryArchetype.Comedy, EmotionFieldId.Rudra).Should().Be(0.25);
    }
    [Fact] public void Ideal_Tod_Table_Pinned()
    {
        DirectorialIntelligenceEngine.IdealTod(StoryArchetype.Quest).Should().Be(8);
        DirectorialIntelligenceEngine.IdealTod(StoryArchetype.Revenge).Should().Be(23);
        DirectorialIntelligenceEngine.IdealTod(StoryArchetype.Rise).Should().Be(6);
        DirectorialIntelligenceEngine.IdealTod(StoryArchetype.Sacrifice).Should().Be(17);
    }
    [Fact] public void Tod_Alignment_Is_Circular()
    {
        // Revenge ideal=23. tod=0 distance circular = 1; tod=12 distance=11.
        var a23 = DirectorialIntelligenceEngine.TodAlignment(StoryArchetype.Revenge, 23);
        var a0  = DirectorialIntelligenceEngine.TodAlignment(StoryArchetype.Revenge, 0);
        var a12 = DirectorialIntelligenceEngine.TodAlignment(StoryArchetype.Revenge, 12);
        a23.Should().Be(1.0);
        a0.Should().BeApproximately(1.0 - 1.0 / 24.0, 1e-12);
        a12.Should().BeApproximately(1.0 - 11.0 / 24.0, 1e-12);
    }

    // ── env-gated facts ──────────────────────────────────────────────
    [Fact] public void Compose_Round_Trip_Verifies()
    {
        if (!Active) return;
        var d = MakeDirective(StoryArchetype.Sacrifice,
            new[]{ EmotionFieldId.Karuna, EmotionFieldId.Vira, EmotionFieldId.Adbhuta },
            new[]{ EmotionFieldId.Hasya });
        var ep = DirectorialIntelligenceEngine.Compose(d, "battlefield", 17, D, E, N);
        SilEngineProposalSigner.Verify(ep, E, N).Should().BeTrue();
        ep.Engine.Should().Be(SilEngineId.DirectorialIntelligence);
        ep.Ns.Should().Be(Ns);
    }

    [Fact] public void Sacrifice_Twilight_Karuna_And_Vira_Tied_Top()
    {
        if (!Active) return;
        // Sacrifice has TWO primaries: Karuna AND Vira. tod=17 (ideal) → both score=1.0
        var d = MakeDirective(StoryArchetype.Sacrifice,
            new[]{ EmotionFieldId.Karuna, EmotionFieldId.Vira, EmotionFieldId.Hasya },
            Array.Empty<EmotionFieldId>());
        var ep = DirectorialIntelligenceEngine.Compose(d, "loc", 17, D, E, N);
        ep.RankedProposals[0].Score.Should().Be(1.0);
        ep.RankedProposals[1].Score.Should().Be(1.0);
        ep.RankedProposals[2].DominantRasa.Should().Be(EmotionFieldId.Hasya);
        ep.RankedProposals[2].Score.Should().BeLessThan(1.0); // background weight
    }

    [Fact] public void Off_Hour_Reduces_Top_Score()
    {
        if (!Active) return;
        var d = MakeDirective(StoryArchetype.Revenge,
            new[]{ EmotionFieldId.Rudra }, Array.Empty<EmotionFieldId>());
        var ideal = DirectorialIntelligenceEngine.Compose(d, "loc", 23, D, E, N);
        var offhr = DirectorialIntelligenceEngine.Compose(d, "loc", 11, D, E, N); // 12 hr offset → max distance
        offhr.RankedProposals[0].Score.Should().BeLessThan(ideal.RankedProposals[0].Score);
    }

    [Fact] public void Scores_Monotone_NonIncreasing()
    {
        if (!Active) return;
        var d = MakeDirective(StoryArchetype.Reunion,
            new[]{ EmotionFieldId.Shringara, EmotionFieldId.Karuna, EmotionFieldId.Hasya, EmotionFieldId.Vira },
            Array.Empty<EmotionFieldId>());
        var ep = DirectorialIntelligenceEngine.Compose(d, "loc", 18, D, E, N);
        for (int i = 1; i < ep.RankedProposals.Count; i++)
            ep.RankedProposals[i].Score.Should().BeLessThanOrEqualTo(ep.RankedProposals[i-1].Score);
    }

    [Fact] public void Determinism_Byte_Identical_Replay()
    {
        if (!Active) return;
        var d = MakeDirective(StoryArchetype.Quest,
            new[]{ EmotionFieldId.Vira, EmotionFieldId.Adbhuta }, Array.Empty<EmotionFieldId>());
        var a = DirectorialIntelligenceEngine.Compose(d, "x", 8, D, E, N);
        var b = DirectorialIntelligenceEngine.Compose(d, "x", 8, D, E, N);
        a.ProposalHashBlake2b.Should().Be(b.ProposalHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Counterfactual_Present_With_Prohibited()
    {
        if (!Active) return;
        var d = MakeDirective(StoryArchetype.Sacrifice,
            new[]{ EmotionFieldId.Karuna },
            new[]{ EmotionFieldId.Hasya });
        var ep = DirectorialIntelligenceEngine.Compose(d, "loc", 17, D, E, N);
        ep.Counterfactual.Should().NotBeNull();
        ep.Counterfactual!.DominantRasa.Should().Be(EmotionFieldId.Hasya);
        ep.Counterfactual.Score.Should().Be(0.0);
    }

    [Fact] public void Counterfactual_Absent_Without_Prohibited()
    {
        if (!Active) return;
        var d = MakeDirective(StoryArchetype.Quest,
            new[]{ EmotionFieldId.Vira }, Array.Empty<EmotionFieldId>());
        var ep = DirectorialIntelligenceEngine.Compose(d, "loc", 8, D, E, N);
        ep.Counterfactual.Should().BeNull();
    }

    [Fact] public void Engine_ReasonTrace_AtLeast3_All_NsPrefixed()
    {
        if (!Active) return;
        var d = MakeDirective(StoryArchetype.Quest,
            new[]{ EmotionFieldId.Vira, EmotionFieldId.Adbhuta }, Array.Empty<EmotionFieldId>());
        var ep = DirectorialIntelligenceEngine.Compose(d, "loc", 8, D, E, N);
        ep.ReasonTrace.Count.Should().BeGreaterThanOrEqualTo(3);
        foreach (var r in ep.ReasonTrace) r.Should().StartWith(Ns + "/");
        foreach (var s in ep.RankedProposals)
        {
            s.ReasonTrace.Count.Should().BeGreaterThanOrEqualTo(3);
            foreach (var r in s.ReasonTrace) r.Should().StartWith(Ns + "/");
        }
    }

    [Fact] public void Blank_Location_Refused()
    {
        if (!Active) return;
        var d = MakeDirective(StoryArchetype.Quest, new[]{ EmotionFieldId.Vira }, Array.Empty<EmotionFieldId>());
        Action act = () => DirectorialIntelligenceEngine.Compose(d, " ", 8, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*location-blank*");
    }

    [Fact] public void Tod_OutOfRange_Refused()
    {
        if (!Active) return;
        var d = MakeDirective(StoryArchetype.Quest, new[]{ EmotionFieldId.Vira }, Array.Empty<EmotionFieldId>());
        Action act = () => DirectorialIntelligenceEngine.Compose(d, "loc", 24, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*tod-ordinal-oor*");
    }

    [Fact] public void Empty_Required_Refused()
    {
        if (!Active) return;
        var d = MakeDirective(StoryArchetype.Quest, Array.Empty<EmotionFieldId>(), Array.Empty<EmotionFieldId>());
        Action act = () => DirectorialIntelligenceEngine.Compose(d, "loc", 8, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*no-required-rasa*");
    }

    [Fact] public void All_13_Archetypes_Composable()
    {
        if (!Active) return;
        foreach (var arch in Enum.GetValues<StoryArchetype>())
        {
            var d = MakeDirective(arch, new[]{ EmotionFieldId.Vira }, Array.Empty<EmotionFieldId>());
            var ep = DirectorialIntelligenceEngine.Compose(d, "loc", 12, D, E, N);
            SilEngineProposalSigner.Verify(ep, E, N).Should().BeTrue();
        }
    }

    [Fact] public void Engine_Distinct_From_Prior_Engines()
    {
        if (!Active) return;
        ((int)SilEngineId.EmotionalTopology).Should().Be(1);
        ((int)SilEngineId.AttentionPhysics).Should().Be(2);
        ((int)SilEngineId.SymbolicVfxLanguage).Should().Be(3);
        ((int)SilEngineId.SoulRhythm).Should().Be(4);
        ((int)SilEngineId.DirectorialIntelligence).Should().Be(5);
    }
}
