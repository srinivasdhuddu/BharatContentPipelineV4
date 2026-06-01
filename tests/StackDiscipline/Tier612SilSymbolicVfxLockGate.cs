// Bharat Cinema OS · Tier 6.12 — SIL SymbolicVfxLanguage engine lock.
// Env: RUN_TIER6_12_SIL_SYMBOLIC_VFX_LOCK=1
// Class name avoids "Live" substring.
// Ns: cinema.sil.engine.symbolic-vfx
// Engine #3 of 6 SIL engines (bridges to Tier 6.3 VfxSymbolicLexicon).

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.NarrativeKernel.V1;
using SharedLibrary.Intelligence.Rvi.V1.Symbolic;
using SharedLibrary.Intelligence.Sil.V1;
using SharedLibrary.Intelligence.Sil.V1.Engines.SymbolicVfx;
using Xunit;

namespace StackDiscipline.Tier612SilSymbolicVfxLockGate;

public sealed class Tier612SilSymbolicVfxLockGate
{
    private const string Ns = "cinema.sil.engine.symbolic-vfx";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_12_SIL_SYMBOLIC_VFX_LOCK") == "1";

    private static VfxSymbolicLexicon SignedLexicon() =>
        VfxSymbolicLexiconSigner.Sign(VfxSymbolicLexiconSigner.MintCanonical(), D, E, N);

    private static RenderBeatDirective Directive() =>
        RenderBeatDirectiveSigner.Mint(
            beatIndex: 11,
            archetype: StoryArchetype.Sacrifice,
            requiredRasas:   new[] { EmotionFieldId.Karuna, EmotionFieldId.Vira, EmotionFieldId.Adbhuta },
            prohibitedRasas: new[] { EmotionFieldId.Hasya },
            constraintTokens: new[] { "telugu-devotional" },
            d: D, eExp: E, n: N);

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Ns_Pinned() => SymbolicVfxLanguageEngine.Ns.Should().Be(Ns);
    [Fact] public void Engine_Ordinal_Reserved_Three() =>
        ((int)SilEngineId.SymbolicVfxLanguage).Should().Be(3);
    [Fact] public void RasaMap_Pinned()
    {
        SymbolicVfxLanguageEngine.MapRasaToSymbol(EmotionFieldId.Adbhuta).Should().Be(VfxSymbolCode.SacredFlame);
        SymbolicVfxLanguageEngine.MapRasaToSymbol(EmotionFieldId.Karuna).Should().Be(VfxSymbolCode.DivineHalo);
        SymbolicVfxLanguageEngine.MapRasaToSymbol(EmotionFieldId.Shanta).Should().Be(VfxSymbolCode.DivineHalo);
        SymbolicVfxLanguageEngine.MapRasaToSymbol(EmotionFieldId.Vira).Should().Be(VfxSymbolCode.WrathStorm);
        SymbolicVfxLanguageEngine.MapRasaToSymbol(EmotionFieldId.Rudra).Should().Be(VfxSymbolCode.WrathStorm);
        SymbolicVfxLanguageEngine.MapRasaToSymbol(EmotionFieldId.Bhaya).Should().Be(VfxSymbolCode.WrathStorm);
        SymbolicVfxLanguageEngine.MapRasaToSymbol(EmotionFieldId.Hasya).Should().Be(VfxSymbolCode.SacredFlame);
    }

    // ── env-gated facts ──────────────────────────────────────────────
    [Fact] public void Compose_Round_Trip_Verifies()
    {
        if (!Active) return;
        var lex = SignedLexicon();
        var d = Directive();
        var ep = SymbolicVfxLanguageEngine.Compose(d, NativityLane.N01Telugu, lex, "kurukshetra", 6, D, E, N);
        SilEngineProposalSigner.Verify(ep, E, N).Should().BeTrue();
        ep.Engine.Should().Be(SilEngineId.SymbolicVfxLanguage);
        ep.EngineOrdinal.Should().Be(3);
        ep.Ns.Should().Be(Ns);
    }

    [Fact] public void RankedShots_Equal_DistinctRequiredRasaCount()
    {
        if (!Active) return;
        var lex = SignedLexicon();
        var d = Directive();
        var ep = SymbolicVfxLanguageEngine.Compose(d, NativityLane.N01Telugu, lex, "loc", 0, D, E, N);
        ep.RankedProposals.Count.Should().Be(3);
    }

    [Fact] public void Scores_Monotone_NonIncreasing()
    {
        if (!Active) return;
        var lex = SignedLexicon();
        var d = Directive();
        var ep = SymbolicVfxLanguageEngine.Compose(d, NativityLane.N01Telugu, lex, "loc", 0, D, E, N);
        for (int i = 1; i < ep.RankedProposals.Count; i++)
            ep.RankedProposals[i].Score.Should().BeLessThanOrEqualTo(ep.RankedProposals[i - 1].Score);
    }

    [Fact] public void Determinism_Byte_Identical_Replay()
    {
        if (!Active) return;
        var lex = SignedLexicon();
        var d = Directive();
        var a = SymbolicVfxLanguageEngine.Compose(d, NativityLane.N03Tamil, lex, "loc", 12, D, E, N);
        var b = SymbolicVfxLanguageEngine.Compose(d, NativityLane.N03Tamil, lex, "loc", 12, D, E, N);
        a.ProposalHashBlake2b.Should().Be(b.ProposalHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Different_Lane_Different_Proposal()
    {
        if (!Active) return;
        var lex = SignedLexicon();
        var d = Directive();
        var n01 = SymbolicVfxLanguageEngine.Compose(d, NativityLane.N01Telugu, lex, "loc", 0, D, E, N);
        var n17 = SymbolicVfxLanguageEngine.Compose(d, NativityLane.N17Nepali, lex, "loc", 0, D, E, N);
        n01.ProposalHashBlake2b.Should().NotBe(n17.ProposalHashBlake2b);
        // N17 (laneOrd=17) > N01 (laneOrd=1) → laneBias higher → BaseStrength higher
        n17.RankedProposals[0].Score.Should().BeGreaterThan(n01.RankedProposals[0].Score);
    }

    [Fact] public void Counterfactual_Present_With_Prohibited()
    {
        if (!Active) return;
        var lex = SignedLexicon();
        var d = Directive();
        var ep = SymbolicVfxLanguageEngine.Compose(d, NativityLane.N01Telugu, lex, "loc", 0, D, E, N);
        ep.Counterfactual.Should().NotBeNull();
        ep.Counterfactual!.DominantRasa.Should().Be(EmotionFieldId.Hasya);
        ep.Counterfactual.Score.Should().Be(0.0);
    }

    [Fact] public void Engine_ReasonTrace_AtLeast3()
    {
        if (!Active) return;
        var lex = SignedLexicon();
        var d = Directive();
        var ep = SymbolicVfxLanguageEngine.Compose(d, NativityLane.N01Telugu, lex, "loc", 0, D, E, N);
        ep.ReasonTrace.Count.Should().BeGreaterThanOrEqualTo(3);
        foreach (var s in ep.RankedProposals)
            s.ReasonTrace.Count.Should().BeGreaterThanOrEqualTo(3);
    }

    [Fact] public void All_ReasonTrace_Entries_NsPrefixed()
    {
        if (!Active) return;
        var lex = SignedLexicon();
        var d = Directive();
        var ep = SymbolicVfxLanguageEngine.Compose(d, NativityLane.N01Telugu, lex, "loc", 0, D, E, N);
        foreach (var entry in ep.ReasonTrace) entry.Should().StartWith(Ns + "/");
        foreach (var s in ep.RankedProposals)
            foreach (var entry in s.ReasonTrace) entry.Should().StartWith(Ns + "/");
    }

    [Fact] public void Unverified_Lexicon_FailClosed()
    {
        if (!Active) return;
        var lex = SignedLexicon();
        // Tamper an entry without re-signing -> Verify should reject -> engine refuses.
        var tampered = lex with { ManifestHashBlake2b = new string('A', 64) };
        var d = Directive();
        Action act = () => SymbolicVfxLanguageEngine.Compose(d, NativityLane.N01Telugu, tampered, "loc", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*lexicon-unverified*");
    }

    [Fact] public void Blank_Location_Refused()
    {
        if (!Active) return;
        var lex = SignedLexicon();
        var d = Directive();
        Action act = () => SymbolicVfxLanguageEngine.Compose(d, NativityLane.N01Telugu, lex, " ", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*location-blank*");
    }

    [Fact] public void Tod_OutOfRange_Refused()
    {
        if (!Active) return;
        var lex = SignedLexicon();
        var d = Directive();
        Action act = () => SymbolicVfxLanguageEngine.Compose(d, NativityLane.N01Telugu, lex, "loc", 24, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*tod-ordinal-oor*");
    }

    [Fact] public void Empty_Required_Refused()
    {
        if (!Active) return;
        var lex = SignedLexicon();
        var d = RenderBeatDirectiveSigner.Mint(
            1, StoryArchetype.Comedy,
            Array.Empty<EmotionFieldId>(), Array.Empty<EmotionFieldId>(),
            new[] { "x" }, D, E, N);
        Action act = () => SymbolicVfxLanguageEngine.Compose(d, NativityLane.N01Telugu, lex, "loc", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*no-required-rasa*");
    }

    [Fact] public void Rasa_Mapping_Reflected_In_Counterfactual()
    {
        if (!Active) return;
        var lex = SignedLexicon();
        var d = Directive(); // prohibited: Hasya → SacredFlame
        var ep = SymbolicVfxLanguageEngine.Compose(d, NativityLane.N01Telugu, lex, "loc", 0, D, E, N);
        ep.Counterfactual!.ReasonTrace[0].Should().Contain($"{(int)VfxSymbolCode.SacredFlame}");
    }

    [Fact] public void Distinct_From_EmotionalTopology_And_Attention_By_Engine_Ordinal()
    {
        if (!Active) return;
        ((int)SilEngineId.EmotionalTopology).Should().Be(1);
        ((int)SilEngineId.AttentionPhysics).Should().Be(2);
        ((int)SilEngineId.SymbolicVfxLanguage).Should().Be(3);
    }
}
