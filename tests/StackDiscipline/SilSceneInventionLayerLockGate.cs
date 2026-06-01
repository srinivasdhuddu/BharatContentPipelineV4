// Bharat Cinema OS · Tier 4.4 · SIL Scene Invention Layer lock gate.
//
// Env: RUN_SIL_LOCK=1

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.NarrativeKernel.V1;
using SharedLibrary.Intelligence.Sil.V1;
using Xunit;

namespace StackDiscipline.SilLockGate;

public sealed class SilSceneInventionLayerLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_SIL_LOCK") == "1";

    private static RenderBeatDirective BuildDirective() =>
        RenderBeatDirectiveSigner.Mint(
            beatIndex: 11,
            archetype: StoryArchetype.Sacrifice,
            requiredRasas:   new[] { EmotionFieldId.Karuna, EmotionFieldId.Vira, EmotionFieldId.Adbhuta },
            prohibitedRasas: new[] { EmotionFieldId.Hasya },
            constraintTokens: new[] { "kannada-formal" },
            d: D, eExp: E, n: N);

    // ---- ungated pins ----

    [Fact] public void Schemas_Pinned()
    {
        ShotProposal.SchemaTag         .Should().Be("cinema.sil.shot.v1");
        SilEngineProposal.SchemaTag    .Should().Be("cinema.sil.engine.proposal.v1");
        SilBundle.SchemaTag            .Should().Be("cinema.sil.bundle.v1");
    }

    [Fact] public void Namespaces_Pinned()
    {
        EmotionalTopologyEngine.Ns.Should().Be("cinema.sil.engine.topology");
        SilEngineProposalSigner.Ns.Should().Be("cinema.sil.engine.proposal");
        SilBundleSigner        .Ns.Should().Be("cinema.sil.bundle");
    }

    [Fact] public void SixEngines_Declared_ContiguousFromOne()
    {
        var vals = Enum.GetValues<SilEngineId>().Select(v => (int)v).OrderBy(x => x).ToArray();
        vals.Length.Should().Be(6);
        vals[0].Should().Be(1);
        vals[^1].Should().Be(6);
        for (int i = 1; i < vals.Length; i++) vals[i].Should().Be(vals[i - 1] + 1);
        SilBundle.MaxEngineCount.Should().Be(6);
        SilBundle.MinEngineCount.Should().Be(1);
    }

    // ---- env-gated facts ----

    [Fact] public void EmotionalTopology_Compose_Yields_ValidProposal_RankedMonotone()
    {
        if (!Active) return;
        var dir = BuildDirective();
        var ep = EmotionalTopologyEngine.Compose(dir, "kurukshetra", 6, D, E, N);

        SilEngineProposalSigner.Verify(ep, E, N).Should().BeTrue();
        ep.Engine.Should().Be(SilEngineId.EmotionalTopology);
        ep.RankedProposals.Count.Should().Be(3); // 3 required rasas
        for (int i = 1; i < ep.RankedProposals.Count; i++)
            ep.RankedProposals[i].Score.Should().BeLessThanOrEqualTo(ep.RankedProposals[i - 1].Score);
    }

    [Fact] public void Engine_ReasonTrace_AtLeast3_PerShotAndPerEngine()
    {
        if (!Active) return;
        var dir = BuildDirective();
        var ep = EmotionalTopologyEngine.Compose(dir, "loc", 12, D, E, N);
        ep.ReasonTrace.Count.Should().BeGreaterThanOrEqualTo(3);
        foreach (var s in ep.RankedProposals)
            s.ReasonTrace.Count.Should().BeGreaterThanOrEqualTo(3);
    }

    [Fact] public void Counterfactual_Emitted_When_Prohibited_Present()
    {
        if (!Active) return;
        var dir = BuildDirective();
        var ep = EmotionalTopologyEngine.Compose(dir, "loc", 0, D, E, N);
        ep.Counterfactual.Should().NotBeNull();
        ep.Counterfactual!.DominantRasa.Should().Be(EmotionFieldId.Hasya);
        ep.Counterfactual.Score.Should().Be(0.0);
    }

    [Fact] public void NoRequiredRasa_Rejected()
    {
        if (!Active) return;
        var dir = RenderBeatDirectiveSigner.Mint(
            1, StoryArchetype.Comedy,
            Array.Empty<EmotionFieldId>(), Array.Empty<EmotionFieldId>(),
            new[] { "x" }, D, E, N);
        Action act = () => EmotionalTopologyEngine.Compose(dir, "loc", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*no-required-rasa*");
    }

    [Fact] public void Blank_Location_Rejected()
    {
        if (!Active) return;
        var dir = BuildDirective();
        Action act = () => EmotionalTopologyEngine.Compose(dir, "   ", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*location-blank*");
    }

    [Fact] public void TimeOfDay_OutOfRange_Rejected()
    {
        if (!Active) return;
        var dir = BuildDirective();
        Action act = () => EmotionalTopologyEngine.Compose(dir, "loc", 24, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*tod-ordinal-oor*");
    }

    [Fact] public void Bundle_MintVerify_RoundTrip_SingleEngine()
    {
        if (!Active) return;
        var dir = BuildDirective();
        var ep  = EmotionalTopologyEngine.Compose(dir, "loc", 6, D, E, N);
        var b   = SilBundleSigner.Mint("scene-001", dir, new[] { ep }, D, E, N, E);
        SilBundleSigner.Verify(b, E, N).Should().BeTrue();
        b.EngineProposals.Count.Should().Be(1);
        b.DirectiveContentId.Should().Be(dir.ContentIdBlake2b);
    }

    [Fact] public void Bundle_Rejects_DuplicateEngine()
    {
        if (!Active) return;
        var dir = BuildDirective();
        var ep  = EmotionalTopologyEngine.Compose(dir, "loc", 6, D, E, N);
        Action act = () => SilBundleSigner.Mint("scene", dir, new[] { ep, ep }, D, E, N, E);
        act.Should().Throw<InvalidOperationException>().WithMessage("*engine-ordinals-not-ascending*");
    }

    [Fact] public void Bundle_Tamper_Breaks_Verify()
    {
        if (!Active) return;
        var dir = BuildDirective();
        var ep  = EmotionalTopologyEngine.Compose(dir, "loc", 6, D, E, N);
        var b   = SilBundleSigner.Mint("scene-002", dir, new[] { ep }, D, E, N, E);
        var bad = b with { SceneId = "scene-evil" };
        SilBundleSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Engine_Tamper_Score_Breaks_Verify()
    {
        if (!Active) return;
        var dir = BuildDirective();
        var ep  = EmotionalTopologyEngine.Compose(dir, "loc", 6, D, E, N);
        var sp0 = ep.RankedProposals[0];
        var forgedShot = sp0 with { Score = 0.42 };
        var forgedShots = ep.RankedProposals.Select((s, i) => i == 0 ? forgedShot : s).ToList();
        var forgedEp = ep with { RankedProposals = forgedShots };
        SilEngineProposalSigner.Verify(forgedEp, E, N).Should().BeFalse();
    }

    [Fact] public void Determinism_Across_Two_Composes()
    {
        if (!Active) return;
        var dir = BuildDirective();
        var a = EmotionalTopologyEngine.Compose(dir, "loc", 6, D, E, N);
        var b = EmotionalTopologyEngine.Compose(dir, "loc", 6, D, E, N);
        a.ContentIdBlake2b   .Should().Be(b.ContentIdBlake2b);
        a.ProposalHashBlake2b.Should().Be(b.ProposalHashBlake2b);
        a.SignatureHex       .Should().Be(b.SignatureHex);
    }

    [Fact] public void Bundle_MaxSix_Boundary_Min1_Boundary()
    {
        if (!Active) return;
        SilBundle.MinEngineCount.Should().Be(1);
        SilBundle.MaxEngineCount.Should().Be(6);
    }

    [Fact] public void Empty_Bundle_Rejected()
    {
        if (!Active) return;
        var dir = BuildDirective();
        Action act = () => SilBundleSigner.Mint("scene", dir, Array.Empty<SilEngineProposal>(), D, E, N, E);
        act.Should().Throw<InvalidOperationException>().WithMessage("*engines-too-few*");
    }
}
