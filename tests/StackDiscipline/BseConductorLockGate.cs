// Bharat Cinema OS · N6 · BSE Conductor Lock Gate.
//
// Rung N6. Plan: src/MyBrotherMemory/N6_LOCKED_PLAN_2026_05_24.md.
// Source: AIM §17 + TASK_BHARAT_SCORE_ENGINE.md.
// Env: RUN_N6_LOCK=1. Ns: "n6.bse.conductor.lock".

namespace StackDiscipline.N6;

using System;
using System.Globalization;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Aad.V1.Director;
using SharedLibrary.Intelligence.Bse.V1.Conductor;
using Xunit;

public sealed class BseConductorLockGate
{
    public const string Ns      = "n6.bse.conductor.lock";
    public const string EnvFlag = "RUN_N6_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string AnchorBody = "{\"motif\":\"warm-hero\"}";
    private const string PriorCsv   = "film_count,3;rasa_mode,karuna";
    private const string BeatHash   = "1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a";
    private const string AttnHash   = "2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b";
    private const string BeatsHash  = "3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c";
    private const string BeatsCsv   = "0,500,1000,1500,2000";
    private const string SceneNode  = "scene/intro/01";
    private const long   Seed       = 4242L;

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static RasaRagaGrammar SignedGrammar() =>
        RasaRagaGrammarSigner.Sign(
            RasaRagaGrammarSigner.Assemble(RasaRagaGrammarSigner.CanonicalBodyV0),
            D, E, N);

    private static CharterTasteAnchor SignedAnchor() =>
        CharterTasteAnchorSigner.Sign(CharterTasteAnchorSigner.Assemble(AnchorBody), D, E, N);

    private static PriorWorkFeatureVector SignedPrior() =>
        PriorWorkFeatureVectorSigner.Sign(PriorWorkFeatureVectorSigner.Assemble(3, PriorCsv), D, E, N);

    // Build a taste vector with explicit dominant rasa (9000 bp dominant, 1000 split across remaining 7 = 142,142,142,143,143,143,143 → sum 998 + 9000 = 9998. Make sum exactly 10000 by giving dominant 9006 and 142×7=994. 9006+994=10000.)
    private static AadTasteVector SignedTaste(string dominantRasa)
    {
        var axes = AadTasteVector.RasaAxes;
        var parts = new string[axes.Count];
        var domBp     = 9006;
        var otherBp   = 142; // 142 * 7 = 994
        for (var i = 0; i < axes.Count; i++)
            parts[i] = axes[i] + ":" + (axes[i] == dominantRasa ? domBp : otherBp).ToString(CultureInfo.InvariantCulture);
        var rasaCsv = string.Join(",", parts);

        var anchor = SignedAnchor();
        var prior  = SignedPrior();
        var unsigned = AadTasteVectorSigner.Assemble(
            anchorHashBlake2b:       anchor.AnchorHashBlake2b,
            priorFeatureHashBlake2b: prior.PriorFeatureHashBlake2b,
            beatHashBlake2b:         BeatHash,
            seed:                    Seed,
            rasaWeightsCsv:          rasaCsv,
            rhythmBiasMilli:         0,
            lightingMotifTag:        AadTasteVector.LightingMotifs[0],
            paletteSkewLabMilli:     "L:0,a:0,b:0",
            visemeRestraintBp:       5000,
            operatorOverrideTag:     "");
        return AadTasteVectorSigner.Sign(unsigned, D, E, N);
    }

    private static BseScoreBundle ComposeSigned(RasaRagaGrammar g, AadTasteVector t,
        string beatsCsv = BeatsCsv, string beatsHash = BeatsHash, long seed = Seed) =>
        BseScoreBundleSigner.Sign(
            BseConductor.Compose(g, t, AttnHash, beatsCsv, beatsHash, SceneNode, seed),
            D, E, N);

    // ─── G-N6-1 : pins ────────────────────────────────────────────────
    [Fact(DisplayName = "G-N6-1 namespaces + schema tags + 8-rasa grammar coverage pinned")]
    public void G_N6_1_pins()
    {
        EnvFlag.Should().Be("RUN_N6_LOCK");
        Ns.Should().Be("n6.bse.conductor.lock");

        RasaRagaGrammar.SchemaTag.Should().Be("cinema.bse.grammar.v1");
        BseScoreBundle.SchemaTag.Should().Be("cinema.bse.score.v1");

        RasaRagaGrammarSigner.Ns.Should().Be("cinema.bse.grammar");
        BseScoreBundleSigner.Ns.Should().Be("cinema.bse.score");
        BseConductor.Ns.Should().Be("cinema.bse.conductor");
        BseConductorGate.Ns.Should().Be("cinema.bse.conductor.gate");

        // Every N5 canonical rasa must resolve in v0 grammar (alignment invariant).
        var g = RasaRagaGrammarSigner.Assemble(RasaRagaGrammarSigner.CanonicalBodyV0);
        foreach (var axis in AadTasteVector.RasaAxes)
            RasaRagaGrammarSigner.TryLookup(g, axis, out _).Should().BeTrue($"{Ns}|grammar-missing-{axis}");
    }

    // ─── G-N6-2 : Grammar roundtrip ───────────────────────────────────
    [Fact(DisplayName = "G-N6-2 RasaRagaGrammarSigner sign+verify roundtrip green")]
    public void G_N6_2_grammar_roundtrip()
    {
        if (!Active) return;
        var g = SignedGrammar();
        g.GrammarHashBlake2b.Should().NotBeNullOrEmpty();
        RasaRagaGrammarSigner.Verify(g, E, N).Should().BeTrue($"{Ns}|grammar-verify-failed");
    }

    // ─── G-N6-3 : Bundle roundtrip (hand-built) ───────────────────────
    [Fact(DisplayName = "G-N6-3 BseScoreBundleSigner sign+verify roundtrip on a hand-built bundle")]
    public void G_N6_3_bundle_roundtrip()
    {
        if (!Active) return;
        var b = BseScoreBundleSigner.Sign(
            BseScoreBundleSigner.Assemble(
                sceneNodeId:             SceneNode,
                tasteHashBlake2b:        "AA",
                attentionHashBlake2b:    AttnHash,
                beatsHashBlake2b:        BeatsHash,
                grammarHashBlake2b:      "BB",
                seed:                    1L,
                dominantRasa:            "karuna",
                ragaUsed:                "Bhairavi",
                talaUsed:                "Jhaptaal",
                tempoBpm:                48,
                scoreEventsCanonicalCsv: "0:65:vadi:200;500:65:vadi:200"),
            D, E, N);
        BseScoreBundleSigner.Verify(b, E, N).Should().BeTrue($"{Ns}|bundle-verify-failed");
    }

    // ─── G-N6-4 : Compose binds all hashes ────────────────────────────
    [Fact(DisplayName = "G-N6-4 Compose binds grammar/taste/attention/beats hashes; preserves scene + seed")]
    public void G_N6_4_compose_binds()
    {
        if (!Active) return;
        var g = SignedGrammar();
        var t = SignedTaste("karuna");
        var b = ComposeSigned(g, t);

        b.GrammarHashBlake2b.Should().Be(g.GrammarHashBlake2b);
        b.TasteHashBlake2b.Should().Be(t.TasteHashBlake2b);
        b.AttentionHashBlake2b.Should().Be(AttnHash);
        b.BeatsHashBlake2b.Should().Be(BeatsHash);
        b.SceneNodeId.Should().Be(SceneNode);
        b.Seed.Should().Be(Seed);
        BseScoreBundleSigner.Verify(b, E, N).Should().BeTrue($"{Ns}|composed-bundle-verify-failed");
    }

    // ─── G-N6-5 : Determinism ─────────────────────────────────────────
    [Fact(DisplayName = "G-N6-5 Determinism: same inputs twice → byte-identical bundle + signature")]
    public void G_N6_5_determinism()
    {
        if (!Active) return;
        var g  = SignedGrammar();
        var t  = SignedTaste("karuna");
        var b1 = ComposeSigned(g, t);
        var b2 = ComposeSigned(g, t);
        b1.BundleHashBlake2b.Should().Be(b2.BundleHashBlake2b);
        b1.SignatureHex.Should().Be(b2.SignatureHex);
        b1.ScoreEventsCanonicalCsv.Should().Be(b2.ScoreEventsCanonicalCsv);
    }

    // ─── G-N6-6 : Counterfactual rasa ─────────────────────────────────
    [Fact(DisplayName = "G-N6-6 Counterfactual: karuna→raudra changes RagaUsed (Bhairavi→Adana) and bundle hash")]
    public void G_N6_6_counterfactual_rasa()
    {
        if (!Active) return;
        var g  = SignedGrammar();
        var tK = SignedTaste("karuna");
        var tR = SignedTaste("raudra");
        var bK = ComposeSigned(g, tK);
        var bR = ComposeSigned(g, tR);

        bK.RagaUsed.Should().Be("Bhairavi");
        bR.RagaUsed.Should().Be("Adana");
        bK.BundleHashBlake2b.Should().NotBe(bR.BundleHashBlake2b);
    }

    // ─── G-N6-7 : Beat alignment (G-BSE2 contract) ────────────────────
    [Fact(DisplayName = "G-N6-7 Every beat tick has a vadi-hit event at the exact tick")]
    public void G_N6_7_beat_alignment()
    {
        if (!Active) return;
        var g = SignedGrammar();
        var t = SignedTaste("karuna");
        var b = ComposeSigned(g, t);

        RasaRagaGrammarSigner.TryLookup(g, "karuna", out var entry).Should().BeTrue();
        BseScoreBundleSigner.TryParseEvents(b.ScoreEventsCanonicalCsv, out var events).Should().BeTrue();

        foreach (var beatTick in BseConductor.ParseBeatTicks(BeatsCsv))
        {
            var hit = false;
            foreach (var ev in events)
                if (ev.StartTickMilli == beatTick && ev.Role == "vadi" && ev.Semitone == entry.VadiSemi)
                { hit = true; break; }
            hit.Should().BeTrue($"{Ns}|beat-{beatTick}-missing-vadi");
        }
    }

    // ─── G-N6-8 : Gate refuses tampered grammar ───────────────────────
    [Fact(DisplayName = "G-N6-8 Gate REFUSES tampered grammar ('score-violation')")]
    public void G_N6_8_gate_refuses_tampered_grammar()
    {
        if (!Active) return;
        var g = SignedGrammar();
        var t = SignedTaste("karuna");
        var b = ComposeSigned(g, t);
        var tampered = g with { GrammarBodyJson = g.GrammarBodyJson.Replace("Bhairavi", "Bhairavz") };
        FluentActions.Invoking(() =>
            BseConductorGate.Validate(tampered, t, AttnHash, BeatsCsv, BeatsHash, b, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.bse.conductor|score-violation");
    }

    // ─── G-N6-9 : Gate refuses tampered bundle ────────────────────────
    [Fact(DisplayName = "G-N6-9 Gate REFUSES tampered bundle ('score-violation')")]
    public void G_N6_9_gate_refuses_tampered_bundle()
    {
        if (!Active) return;
        var g = SignedGrammar();
        var t = SignedTaste("karuna");
        var b = ComposeSigned(g, t);
        var tampered = b with { TempoBpm = b.TempoBpm + 1 };
        FluentActions.Invoking(() =>
            BseConductorGate.Validate(g, t, AttnHash, BeatsCsv, BeatsHash, tampered, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.bse.conductor|score-violation");
    }

    // ─── G-N6-10 : Gate refuses raga-mismatch ─────────────────────────
    [Fact(DisplayName = "G-N6-10 Gate REFUSES bundle whose RagaUsed is not the primary for its DominantRasa")]
    public void G_N6_10_gate_refuses_raga_mismatch()
    {
        if (!Active) return;
        var g = SignedGrammar();
        var t = SignedTaste("karuna");
        var b = ComposeSigned(g, t);
        // Re-sign a bundle whose RagaUsed is wrong (Adana instead of Bhairavi).
        var mutated = BseScoreBundleSigner.Sign(b with { RagaUsed = "Adana" }, D, E, N);
        BseScoreBundleSigner.Verify(mutated, E, N).Should().BeTrue($"{Ns}|fixture-resign-failed");
        FluentActions.Invoking(() =>
            BseConductorGate.Validate(g, t, AttnHash, BeatsCsv, BeatsHash, mutated, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.bse.conductor|score-violation");
    }

    // ─── G-N6-11 : Gate refuses foreign beats hash ────────────────────
    [Fact(DisplayName = "G-N6-11 Gate REFUSES bundle bound to a DIFFERENT beats hash")]
    public void G_N6_11_gate_refuses_foreign_beats()
    {
        if (!Active) return;
        var g = SignedGrammar();
        var t = SignedTaste("karuna");
        var b = ComposeSigned(g, t);
        var foreignHash = new string('f', 64);
        FluentActions.Invoking(() =>
            BseConductorGate.Validate(g, t, AttnHash, BeatsCsv, foreignHash, b, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.bse.conductor|score-violation");
    }

    // ─── G-N6-12 : Charter Rule 13 surveillance ───────────────────────
    [Fact(DisplayName = "G-N6-12 Public surfaces contain no pixel/video/frame substrings")]
    public void G_N6_12_charter_rule_13()
    {
        var surfaces = new[]
        {
            typeof(RasaRagaGrammar),
            typeof(BseScoreBundle),
            typeof(BseScoreEvent),
        };
        foreach (var ty in surfaces)
        {
            foreach (var p in ty.GetProperties())
            {
                var name = p.Name.ToLowerInvariant();
                name.Should().NotContain("pixel", $"{Ns}|forbidden-pixel-on-{ty.Name}");
                name.Should().NotContain("video", $"{Ns}|forbidden-video-on-{ty.Name}");
                name.Should().NotContain("frame", $"{Ns}|forbidden-frame-on-{ty.Name}");
            }
        }
    }
}
