// Bharat Cinema OS · Tier 6.15 — SIL CinematicDiscovery engine lock.
// Env: RUN_TIER6_15_SIL_CINEMATIC_DISCOVERY_LOCK=1
// Ns: cinema.sil.engine.cinematic-discovery
// Engine #6 of 6 (closes TASK_SIL_SCENE_INVENTION_LAYER fully).

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.NarrativeKernel.V1;
using SharedLibrary.Intelligence.Rvi.V1.Symbolic;
using SharedLibrary.Intelligence.Runtime.VfxDiscovery.V1;
using SharedLibrary.Intelligence.Sil.V1;
using SharedLibrary.Intelligence.Sil.V1.Engines.CinematicDiscovery;
using Xunit;

namespace StackDiscipline.Tier615SilCinematicDiscoveryLockGate;

public sealed class Tier615SilCinematicDiscoveryLockGate
{
    private const string Ns = "cinema.sil.engine.cinematic-discovery";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_15_SIL_CINEMATIC_DISCOVERY_LOCK") == "1";

    private static EnsEmotionalTensor SignedTensor(string beat = "beat-cd-1") =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Sample(beat, seed: 17),
            D, E, N);

    private static VfxDiscoveryProposal Discovery(NativityLane lane, string beat = "beat-cd-1") =>
        VfxDiscoveryLoop.Propose(SignedTensor(beat), lane, D, E, N);

    private static RenderBeatDirective Directive(
        EmotionFieldId[] required,
        EmotionFieldId[] prohibited) =>
        RenderBeatDirectiveSigner.Mint(
            beatIndex: 9,
            archetype: StoryArchetype.Discovery,
            requiredRasas: required,
            prohibitedRasas: prohibited,
            constraintTokens: new[] { "novel" },
            d: D, eExp: E, n: N);

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Ns_Pinned() => CinematicDiscoveryEngine.Ns.Should().Be(Ns);
    [Fact] public void Engine_Ordinal_Reserved_Six() =>
        ((int)SilEngineId.CinematicDiscovery).Should().Be(6);
    [Fact] public void Base_Score_Pinned() =>
        CinematicDiscoveryEngine.BaseScore.Should().Be(0.50);
    [Fact] public void Rasa_To_Symbol_Map_Pinned()
    {
        CinematicDiscoveryEngine.MapRasaToSymbol(EmotionFieldId.Adbhuta).Should().Be(VfxSymbolCode.SacredFlame);
        CinematicDiscoveryEngine.MapRasaToSymbol(EmotionFieldId.Karuna).Should().Be(VfxSymbolCode.DivineHalo);
        CinematicDiscoveryEngine.MapRasaToSymbol(EmotionFieldId.Shanta).Should().Be(VfxSymbolCode.DivineHalo);
        CinematicDiscoveryEngine.MapRasaToSymbol(EmotionFieldId.Shringara).Should().Be(VfxSymbolCode.DivineHalo);
        CinematicDiscoveryEngine.MapRasaToSymbol(EmotionFieldId.Rudra).Should().Be(VfxSymbolCode.WrathStorm);
        CinematicDiscoveryEngine.MapRasaToSymbol(EmotionFieldId.Vira).Should().Be(VfxSymbolCode.WrathStorm);
        CinematicDiscoveryEngine.MapRasaToSymbol(EmotionFieldId.Bhaya).Should().Be(VfxSymbolCode.WrathStorm);
        CinematicDiscoveryEngine.MapRasaToSymbol(EmotionFieldId.Hasya).Should().Be(VfxSymbolCode.SacredFlame);
        CinematicDiscoveryEngine.MapRasaToSymbol(EmotionFieldId.Bibhatsa).Should().Be(VfxSymbolCode.SacredFlame);
    }

    // ── env-gated facts ──────────────────────────────────────────────
    [Fact] public void Compose_Round_Trip_Verifies()
    {
        if (!Active) return;
        var disc = Discovery(NativityLane.N02Hindi);
        var d = Directive(new[]{ EmotionFieldId.Karuna, EmotionFieldId.Vira, EmotionFieldId.Adbhuta },
                           new[]{ EmotionFieldId.Hasya });
        var ep = CinematicDiscoveryEngine.Compose(d, NativityLane.N02Hindi, disc, "studio", 12, D, E, N);
        SilEngineProposalSigner.Verify(ep, E, N).Should().BeTrue();
        ep.Engine.Should().Be(SilEngineId.CinematicDiscovery);
        ep.Ns.Should().Be(Ns);
    }

    [Fact] public void RankedShots_Equal_DistinctRequiredCount()
    {
        if (!Active) return;
        var disc = Discovery(NativityLane.N02Hindi);
        var d = Directive(new[]{ EmotionFieldId.Karuna, EmotionFieldId.Vira, EmotionFieldId.Adbhuta },
                           Array.Empty<EmotionFieldId>());
        var ep = CinematicDiscoveryEngine.Compose(d, NativityLane.N02Hindi, disc, "loc", 0, D, E, N);
        ep.RankedProposals.Count.Should().Be(3);
    }

    [Fact] public void Scores_Monotone_NonIncreasing()
    {
        if (!Active) return;
        var disc = Discovery(NativityLane.N02Hindi);
        var d = Directive(new[]{ EmotionFieldId.Karuna, EmotionFieldId.Vira, EmotionFieldId.Adbhuta },
                           Array.Empty<EmotionFieldId>());
        var ep = CinematicDiscoveryEngine.Compose(d, NativityLane.N02Hindi, disc, "loc", 0, D, E, N);
        for (int i = 1; i < ep.RankedProposals.Count; i++)
            ep.RankedProposals[i].Score.Should().BeLessThanOrEqualTo(ep.RankedProposals[i-1].Score);
    }

    [Fact] public void Determinism_Byte_Identical_Replay()
    {
        if (!Active) return;
        var disc = Discovery(NativityLane.N02Hindi);
        var d = Directive(new[]{ EmotionFieldId.Karuna, EmotionFieldId.Vira },
                           Array.Empty<EmotionFieldId>());
        var a = CinematicDiscoveryEngine.Compose(d, NativityLane.N02Hindi, disc, "loc", 6, D, E, N);
        var b = CinematicDiscoveryEngine.Compose(d, NativityLane.N02Hindi, disc, "loc", 6, D, E, N);
        a.ProposalHashBlake2b.Should().Be(b.ProposalHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Score_Equals_Base_Plus_Delta_Clamped()
    {
        if (!Active) return;
        var disc = Discovery(NativityLane.N02Hindi);
        var d = Directive(new[]{ EmotionFieldId.Karuna }, Array.Empty<EmotionFieldId>());
        var ep = CinematicDiscoveryEngine.Compose(d, NativityLane.N02Hindi, disc, "loc", 0, D, E, N);
        var deltaHalo = disc.DeltaHalo;
        var expected = Math.Clamp(0.50 + deltaHalo, 0.0, 1.0);
        ep.RankedProposals[0].Score.Should().BeApproximately(expected, 1e-12);
    }

    [Fact] public void Counterfactual_Present_With_Prohibited()
    {
        if (!Active) return;
        var disc = Discovery(NativityLane.N02Hindi);
        var d = Directive(new[]{ EmotionFieldId.Karuna },
                           new[]{ EmotionFieldId.Hasya });
        var ep = CinematicDiscoveryEngine.Compose(d, NativityLane.N02Hindi, disc, "loc", 0, D, E, N);
        ep.Counterfactual.Should().NotBeNull();
        ep.Counterfactual!.DominantRasa.Should().Be(EmotionFieldId.Hasya);
        ep.Counterfactual.Score.Should().Be(0.0);
    }

    [Fact] public void Counterfactual_Absent_Without_Prohibited()
    {
        if (!Active) return;
        var disc = Discovery(NativityLane.N02Hindi);
        var d = Directive(new[]{ EmotionFieldId.Karuna }, Array.Empty<EmotionFieldId>());
        var ep = CinematicDiscoveryEngine.Compose(d, NativityLane.N02Hindi, disc, "loc", 0, D, E, N);
        ep.Counterfactual.Should().BeNull();
    }

    [Fact] public void Engine_ReasonTrace_AtLeast3_All_NsPrefixed()
    {
        if (!Active) return;
        var disc = Discovery(NativityLane.N02Hindi);
        var d = Directive(new[]{ EmotionFieldId.Karuna }, Array.Empty<EmotionFieldId>());
        var ep = CinematicDiscoveryEngine.Compose(d, NativityLane.N02Hindi, disc, "loc", 0, D, E, N);
        ep.ReasonTrace.Count.Should().BeGreaterThanOrEqualTo(3);
        foreach (var r in ep.ReasonTrace) r.Should().StartWith(Ns + "/");
        foreach (var s in ep.RankedProposals)
        {
            s.ReasonTrace.Count.Should().BeGreaterThanOrEqualTo(3);
            foreach (var r in s.ReasonTrace) r.Should().StartWith(Ns + "/");
        }
    }

    [Fact] public void Unverified_Discovery_FailClosed()
    {
        if (!Active) return;
        var disc = Discovery(NativityLane.N02Hindi);
        var tampered = disc with { ProposalHashBlake2b = new string('A', 64) };
        var d = Directive(new[]{ EmotionFieldId.Karuna }, Array.Empty<EmotionFieldId>());
        Action act = () => CinematicDiscoveryEngine.Compose(d, NativityLane.N02Hindi, tampered, "loc", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*discovery-unverified*");
    }

    [Fact] public void Lane_Mismatch_FailClosed()
    {
        if (!Active) return;
        // Discovery proposal carries N02Hindi tag but we invoke as N03Tamil
        var disc = Discovery(NativityLane.N02Hindi);
        var d = Directive(new[]{ EmotionFieldId.Karuna }, Array.Empty<EmotionFieldId>());
        Action act = () => CinematicDiscoveryEngine.Compose(d, NativityLane.N03Tamil, disc, "loc", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*discovery-lane-mismatch*");
    }

    [Fact] public void Blank_Location_Refused()
    {
        if (!Active) return;
        var disc = Discovery(NativityLane.N02Hindi);
        var d = Directive(new[]{ EmotionFieldId.Karuna }, Array.Empty<EmotionFieldId>());
        Action act = () => CinematicDiscoveryEngine.Compose(d, NativityLane.N02Hindi, disc, " ", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*location-blank*");
    }

    [Fact] public void Tod_OutOfRange_Refused()
    {
        if (!Active) return;
        var disc = Discovery(NativityLane.N02Hindi);
        var d = Directive(new[]{ EmotionFieldId.Karuna }, Array.Empty<EmotionFieldId>());
        Action act = () => CinematicDiscoveryEngine.Compose(d, NativityLane.N02Hindi, disc, "loc", 24, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*tod-ordinal-oor*");
    }

    [Fact] public void Empty_Required_Refused()
    {
        if (!Active) return;
        var disc = Discovery(NativityLane.N02Hindi);
        var d = Directive(Array.Empty<EmotionFieldId>(), Array.Empty<EmotionFieldId>());
        Action act = () => CinematicDiscoveryEngine.Compose(d, NativityLane.N02Hindi, disc, "loc", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*no-required-rasa*");
    }

    [Fact] public void Sil_Engine_Family_Fully_Live_Six_Of_Six()
    {
        if (!Active) return;
        ((int)SilEngineId.EmotionalTopology).Should().Be(1);
        ((int)SilEngineId.AttentionPhysics).Should().Be(2);
        ((int)SilEngineId.SymbolicVfxLanguage).Should().Be(3);
        ((int)SilEngineId.SoulRhythm).Should().Be(4);
        ((int)SilEngineId.DirectorialIntelligence).Should().Be(5);
        ((int)SilEngineId.CinematicDiscovery).Should().Be(6);
        Enum.GetValues<SilEngineId>().Length.Should().Be(6);
    }
}
