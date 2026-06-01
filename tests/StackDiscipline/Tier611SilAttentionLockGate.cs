// Bharat Cinema OS · Tier 6.11 — SIL AttentionPhysics engine lock.
// Env: RUN_TIER6_11_SIL_ATTENTION_LOCK=1
// Class name avoids "Live" substring.
// Ns: cinema.sil.engine.attention
// Engine #2 of 6 SIL engines (Engine #1 EmotionalTopology shipped Tier 4.4).

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.NarrativeKernel.V1;
using SharedLibrary.Intelligence.Sil.V1;
using SharedLibrary.Intelligence.Sil.V1.Engines.Attention;
using Xunit;

namespace StackDiscipline.Tier611SilAttentionLockGate;

public sealed class Tier611SilAttentionLockGate
{
    private const string Ns = "cinema.sil.engine.attention";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_11_SIL_ATTENTION_LOCK") == "1";

    private static RenderBeatDirective Directive() =>
        RenderBeatDirectiveSigner.Mint(
            beatIndex: 11,
            archetype: StoryArchetype.Sacrifice,
            requiredRasas:   new[] { EmotionFieldId.Karuna, EmotionFieldId.Vira, EmotionFieldId.Adbhuta },
            prohibitedRasas: new[] { EmotionFieldId.Hasya },
            constraintTokens: new[] { "telugu-formal" },
            d: D, eExp: E, n: N);

    private static RenderBeatDirective DirectiveNoProhibited() =>
        RenderBeatDirectiveSigner.Mint(
            beatIndex: 0,
            archetype: StoryArchetype.Comedy,
            requiredRasas:   new[] { EmotionFieldId.Hasya, EmotionFieldId.Shringara },
            prohibitedRasas: Array.Empty<EmotionFieldId>(),
            constraintTokens: new[] { "tamil-festival" },
            d: D, eExp: E, n: N);

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Ns_Pinned() => AttentionPhysicsEngine.Ns.Should().Be(Ns);
    [Fact] public void Engine_Ordinal_Reserved_Two() =>
        ((int)SilEngineId.AttentionPhysics).Should().Be(2);
    [Fact] public void Camera_Weight_Bounds_Pinned()
    {
        AttentionPhysicsEngine.CameraGrammarWeightMin.Should().Be(0.0);
        AttentionPhysicsEngine.CameraGrammarWeightMax.Should().Be(1.0);
        AttentionPhysicsEngine.CameraGrammarGainCoefficient.Should().Be(0.5);
    }

    // ── env-gated facts ──────────────────────────────────────────────
    [Fact] public void Compose_Round_Trip_Verifies()
    {
        if (!Active) return;
        var d = Directive();
        var ep = AttentionPhysicsEngine.Compose(d, "kurukshetra", 6, 0.5, D, E, N);
        SilEngineProposalSigner.Verify(ep, E, N).Should().BeTrue();
        ep.Engine.Should().Be(SilEngineId.AttentionPhysics);
        ep.EngineOrdinal.Should().Be(2);
        ep.Ns.Should().Be(Ns);
    }

    [Fact] public void RankedShots_Equal_RequiredRasaCount()
    {
        if (!Active) return;
        var d = Directive();
        var ep = AttentionPhysicsEngine.Compose(d, "loc", 0, 0.0, D, E, N);
        ep.RankedProposals.Count.Should().Be(3);
    }

    [Fact] public void RankedShots_Order_Is_Descending_By_RasaOrdinal()
    {
        if (!Active) return;
        var d = Directive(); // Karuna=?, Vira=?, Adbhuta=? — engine sorts desc
        var ep = AttentionPhysicsEngine.Compose(d, "loc", 0, 0.0, D, E, N);
        var ordinals = ep.RankedProposals.Select(s => (int)s.DominantRasa).ToArray();
        for (int i = 1; i < ordinals.Length; i++)
            ordinals[i].Should().BeLessThan(ordinals[i - 1]);
    }

    [Fact] public void Scores_Monotone_NonIncreasing()
    {
        if (!Active) return;
        var d = Directive();
        var ep = AttentionPhysicsEngine.Compose(d, "loc", 0, 0.5, D, E, N);
        for (int i = 1; i < ep.RankedProposals.Count; i++)
            ep.RankedProposals[i].Score.Should().BeLessThanOrEqualTo(ep.RankedProposals[i - 1].Score);
    }

    [Fact] public void Higher_CameraWeight_Yields_Higher_NonTop_Score()
    {
        if (!Active) return;
        // Top shot always saturates at ScoreMax (N/N*gain ≥1.0 once gain≥1).
        // Use second-ranked shot to observe the gain effect.
        var d = Directive(); // 3 required rasas
        var low  = AttentionPhysicsEngine.Compose(d, "loc", 0, 0.0, D, E, N);
        var high = AttentionPhysicsEngine.Compose(d, "loc", 0, 1.0, D, E, N);
        high.RankedProposals[1].Score.Should().BeGreaterThan(low.RankedProposals[1].Score);
    }

    [Fact] public void Score_Capped_At_ScoreMax()
    {
        if (!Active) return;
        // With cameraWeight=1.0 and 2 rasas, top raw = (2/2)*1.5 = 1.5 → clamped to 1.0
        var d = DirectiveNoProhibited();
        var ep = AttentionPhysicsEngine.Compose(d, "loc", 0, 1.0, D, E, N);
        ep.RankedProposals[0].Score.Should().Be(ShotProposal.ScoreMax);
    }

    [Fact] public void Determinism_Byte_Identical_Replay()
    {
        if (!Active) return;
        var d = Directive();
        var a = AttentionPhysicsEngine.Compose(d, "loc", 12, 0.3, D, E, N);
        var b = AttentionPhysicsEngine.Compose(d, "loc", 12, 0.3, D, E, N);
        a.ProposalHashBlake2b.Should().Be(b.ProposalHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Counterfactual_Present_With_Prohibited()
    {
        if (!Active) return;
        var d = Directive();
        var ep = AttentionPhysicsEngine.Compose(d, "loc", 0, 0.0, D, E, N);
        ep.Counterfactual.Should().NotBeNull();
        ep.Counterfactual!.DominantRasa.Should().Be(EmotionFieldId.Hasya);
        ep.Counterfactual.Score.Should().Be(0.0);
    }

    [Fact] public void Counterfactual_Absent_Without_Prohibited()
    {
        if (!Active) return;
        var d = DirectiveNoProhibited();
        var ep = AttentionPhysicsEngine.Compose(d, "loc", 0, 0.0, D, E, N);
        ep.Counterfactual.Should().BeNull();
    }

    [Fact] public void Engine_ReasonTrace_At_Least_3_Entries()
    {
        if (!Active) return;
        var d = Directive();
        var ep = AttentionPhysicsEngine.Compose(d, "loc", 0, 0.0, D, E, N);
        ep.ReasonTrace.Count.Should().BeGreaterThanOrEqualTo(3);
        foreach (var s in ep.RankedProposals)
            s.ReasonTrace.Count.Should().BeGreaterThanOrEqualTo(3);
    }

    [Fact] public void All_ReasonTrace_Entries_NsPrefixed()
    {
        if (!Active) return;
        var d = Directive();
        var ep = AttentionPhysicsEngine.Compose(d, "loc", 0, 0.0, D, E, N);
        foreach (var entry in ep.ReasonTrace)
            entry.Should().StartWith(Ns + "/");
        foreach (var s in ep.RankedProposals)
            foreach (var entry in s.ReasonTrace)
                entry.Should().StartWith(Ns + "/");
    }

    [Fact] public void Blank_Location_Refused()
    {
        if (!Active) return;
        var d = Directive();
        Action act = () => AttentionPhysicsEngine.Compose(d, "  ", 0, 0.0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*location-blank*");
    }

    [Fact] public void Tod_Out_Of_Range_Refused()
    {
        if (!Active) return;
        var d = Directive();
        Action act = () => AttentionPhysicsEngine.Compose(d, "loc", 24, 0.0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*tod-ordinal-oor*");
    }

    [Fact] public void Camera_Weight_Out_Of_Range_Refused()
    {
        if (!Active) return;
        var d = Directive();
        Action act = () => AttentionPhysicsEngine.Compose(d, "loc", 0, 1.5, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*cam-weight-oor*");
    }

    [Fact] public void Camera_Weight_NaN_Refused()
    {
        if (!Active) return;
        var d = Directive();
        Action act = () => AttentionPhysicsEngine.Compose(d, "loc", 0, double.NaN, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*cam-weight-non-finite*");
    }

    [Fact] public void Empty_Required_Rasa_Refused()
    {
        if (!Active) return;
        var d = RenderBeatDirectiveSigner.Mint(
            1, StoryArchetype.Comedy,
            Array.Empty<EmotionFieldId>(), Array.Empty<EmotionFieldId>(),
            new[] { "x" }, D, E, N);
        Action act = () => AttentionPhysicsEngine.Compose(d, "loc", 0, 0.0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*no-required-rasa*");
    }

    [Fact] public void Distinct_From_EmotionalTopology_Engine_Ordinal()
    {
        if (!Active) return;
        var d = Directive();
        var att = AttentionPhysicsEngine.Compose(d, "loc", 0, 0.0, D, E, N);
        var top = EmotionalTopologyEngine.Compose(d, "loc", 0, D, E, N);
        att.EngineOrdinal.Should().NotBe(top.EngineOrdinal);
        att.Ns.Should().NotBe(top.Ns);
    }
}
