// Bharat Cinema OS · N5 · Autonomous Artistic Director Lock Gate.
//
// Rung N5 of the pre-Film#1 innovation ladder. Locked plan at
// src/MyBrotherMemory/N5_LOCKED_PLAN_2026_05_24.md. Source:
// §14 of BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md.
//
// Twelve falsifying contracts G-N5-1..G-N5-12.
// Env: RUN_N5_LOCK=1. Reason-trace Ns: "n5.aad.director.lock".
// Charter RSA triple: D=2753, E=17, N=3233.

namespace StackDiscipline.N5;

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Aad.V1.Director;
using Xunit;

public sealed class AadDirectorLockGate
{
    public const string Ns      = "n5.aad.director.lock";
    public const string EnvFlag = "RUN_N5_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string AnchorBody     = "{\"motif\":\"warm-hero\",\"mudra\":\"bharatanatyam\"}";
    private const string PriorCsvA      = "film_count,3;rasa_mode,shringara;avg_lighting,2700K";
    private const string PriorCsvB      = "film_count,4;rasa_mode,karuna;avg_lighting,5600K";
    private const string BeatHash       = "1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a";
    private const long   Seed           = 4242L;

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static CharterTasteAnchor SignedAnchor(string body = AnchorBody) =>
        CharterTasteAnchorSigner.Sign(CharterTasteAnchorSigner.Assemble(body), D, E, N);

    private static PriorWorkFeatureVector SignedPrior(int films = 3, string csv = PriorCsvA) =>
        PriorWorkFeatureVectorSigner.Sign(PriorWorkFeatureVectorSigner.Assemble(films, csv), D, E, N);

    private static AadTasteVector Decide(CharterTasteAnchor a, PriorWorkFeatureVector p, string beat = BeatHash, long seed = Seed) =>
        AadTasteVectorSigner.Sign(AutonomousArtisticDirector.Decide(a, p, beat, seed), D, E, N);

    // ─── G-N5-1 : pins ────────────────────────────────────────────────
    [Fact(DisplayName = "G-N5-1 namespaces + schema tags + env flag pinned")]
    public void G_N5_1_pins()
    {
        EnvFlag.Should().Be("RUN_N5_LOCK", $"{Ns}|env-flag-rename-forbidden");
        Ns.Should().Be("n5.aad.director.lock", $"{Ns}|ns-rename-forbidden");

        CharterTasteAnchor.SchemaTag.Should().Be("cinema.aad.anchor.v1");
        PriorWorkFeatureVector.SchemaTag.Should().Be("cinema.aad.prior.v1");
        AadTasteVector.SchemaTag.Should().Be("cinema.aad.taste.v1");

        CharterTasteAnchorSigner.Ns.Should().Be("cinema.aad.anchor");
        PriorWorkFeatureVectorSigner.Ns.Should().Be("cinema.aad.prior");
        AadTasteVectorSigner.Ns.Should().Be("cinema.aad.taste");
        AutonomousArtisticDirector.Ns.Should().Be("cinema.aad.director");
        AutonomousArtisticDirectorGate.Ns.Should().Be("cinema.aad.director.gate");

        AadTasteVector.RasaAxes.Count.Should().Be(8, $"{Ns}|rasa-axis-count-drift");
        AadTasteVector.LightingMotifs.Count.Should().Be(24, $"{Ns}|lighting-motif-count-drift");
    }

    // ─── G-N5-2 : Anchor roundtrip ────────────────────────────────────
    [Fact(DisplayName = "G-N5-2 CharterTasteAnchorSigner sign+verify roundtrip green")]
    public void G_N5_2_anchor_roundtrip()
    {
        if (!Active) return;
        var a = SignedAnchor();
        a.AnchorHashBlake2b.Should().NotBeNullOrEmpty();
        CharterTasteAnchorSigner.Verify(a, E, N).Should().BeTrue($"{Ns}|anchor-verify-failed");
    }

    // ─── G-N5-3 : Prior roundtrip ─────────────────────────────────────
    [Fact(DisplayName = "G-N5-3 PriorWorkFeatureVectorSigner sign+verify roundtrip green")]
    public void G_N5_3_prior_roundtrip()
    {
        if (!Active) return;
        var p = SignedPrior();
        p.PriorFeatureHashBlake2b.Should().NotBeNullOrEmpty();
        PriorWorkFeatureVectorSigner.Verify(p, E, N).Should().BeTrue($"{Ns}|prior-verify-failed");
    }

    // ─── G-N5-4 : Decide produces verifiable, byte-bound vector ───────
    [Fact(DisplayName = "G-N5-4 Decide produces signature-verifiable vector byte-bound to inputs + seed")]
    public void G_N5_4_decide_binds_inputs()
    {
        if (!Active) return;
        var a = SignedAnchor();
        var p = SignedPrior();
        var t = Decide(a, p);

        t.AnchorHashBlake2b.Should().Be(a.AnchorHashBlake2b, $"{Ns}|taste-not-bound-to-anchor");
        t.PriorFeatureHashBlake2b.Should().Be(p.PriorFeatureHashBlake2b, $"{Ns}|taste-not-bound-to-prior");
        t.BeatHashBlake2b.Should().Be(BeatHash, $"{Ns}|taste-not-bound-to-beat");
        t.Seed.Should().Be(Seed, $"{Ns}|taste-seed-not-preserved");
        AadTasteVectorSigner.Verify(t, E, N).Should().BeTrue($"{Ns}|taste-verify-failed");
    }

    // ─── G-N5-5 : Determinism (same seed → same taste) ────────────────
    [Fact(DisplayName = "G-N5-5 Determinism: same (anchor, prior, beat, seed) → byte-identical taste")]
    public void G_N5_5_determinism()
    {
        if (!Active) return;
        var a = SignedAnchor();
        var p = SignedPrior();
        var t1 = Decide(a, p);
        var t2 = Decide(a, p);
        t1.TasteHashBlake2b.Should().Be(t2.TasteHashBlake2b, $"{Ns}|taste-non-deterministic");
        t1.SignatureHex.Should().Be(t2.SignatureHex, $"{Ns}|taste-signature-non-deterministic");
    }

    // ─── G-N5-6 : Counterfactual sensitivity on prior ─────────────────
    [Fact(DisplayName = "G-N5-6 Counterfactual: swapping prior changes TasteHashBlake2b")]
    public void G_N5_6_counterfactual_prior()
    {
        if (!Active) return;
        var a   = SignedAnchor();
        var pA  = SignedPrior(3, PriorCsvA);
        var pB  = SignedPrior(4, PriorCsvB);
        var tA  = Decide(a, pA);
        var tB  = Decide(a, pB);
        tA.TasteHashBlake2b.Should().NotBe(tB.TasteHashBlake2b,
            $"{Ns}|counterfactual-not-sensitive-to-prior");
    }

    // ─── G-N5-7 : Closed-form integrity ───────────────────────────────
    [Fact(DisplayName = "G-N5-7 RasaWeightsCsv: exactly 8 canonical axes, basis-points sum to 10000")]
    public void G_N5_7_rasa_sum_integrity()
    {
        if (!Active) return;
        var t = Decide(SignedAnchor(), SignedPrior());
        var parts = t.RasaWeightsCsv.Split(',');
        parts.Length.Should().Be(8);
        long sum = 0;
        for (var i = 0; i < parts.Length; i++)
        {
            var seg = parts[i].Split(':');
            seg.Length.Should().Be(2);
            seg[0].Should().Be(AadTasteVector.RasaAxes[i], $"{Ns}|rasa-axis-order-drift");
            sum += int.Parse(seg[1], System.Globalization.CultureInfo.InvariantCulture);
        }
        sum.Should().Be(10000, $"{Ns}|rasa-sum-not-10000");
    }

    // ─── G-N5-8 : Gate refuses tampered anchor ────────────────────────
    [Fact(DisplayName = "G-N5-8 Gate REFUSES tampered anchor ('director-violation')")]
    public void G_N5_8_gate_refuses_tampered_anchor()
    {
        if (!Active) return;
        var a = SignedAnchor();
        var p = SignedPrior();
        var t = Decide(a, p);
        var tamperedAnchor = a with { AnchorBodyJson = "{\"motif\":\"tampered\"}" };
        FluentActions.Invoking(() => AutonomousArtisticDirectorGate.Validate(tamperedAnchor, p, t, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.aad|director-violation", $"{Ns}|wrong-refusal-reason");
    }

    // ─── G-N5-9 : Gate refuses tampered taste ─────────────────────────
    [Fact(DisplayName = "G-N5-9 Gate REFUSES tampered taste vector ('director-violation')")]
    public void G_N5_9_gate_refuses_tampered_taste()
    {
        if (!Active) return;
        var a = SignedAnchor();
        var p = SignedPrior();
        var t = Decide(a, p);
        var currentIdx = 0;
        for (var i = 0; i < AadTasteVector.LightingMotifs.Count; i++)
            if (AadTasteVector.LightingMotifs[i] == t.LightingMotifTag) { currentIdx = i; break; }
        var tampered = t with { LightingMotifTag = AadTasteVector.LightingMotifs[(currentIdx + 1) % AadTasteVector.LightingMotifs.Count] };
        FluentActions.Invoking(() => AutonomousArtisticDirectorGate.Validate(a, p, tampered, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.aad|director-violation");
    }

    // ─── G-N5-10 : Gate refuses mismatched prior binding ──────────────
    [Fact(DisplayName = "G-N5-10 Gate REFUSES taste bound to a DIFFERENT prior ('director-violation')")]
    public void G_N5_10_gate_refuses_foreign_prior()
    {
        if (!Active) return;
        var a   = SignedAnchor();
        var pA  = SignedPrior(3, PriorCsvA);
        var pB  = SignedPrior(4, PriorCsvB);
        var tForA = Decide(a, pA);
        FluentActions.Invoking(() => AutonomousArtisticDirectorGate.Validate(a, pB, tForA, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.aad|director-violation");
    }

    // ─── G-N5-11 : Gate refuses non-empty operator override ───────────
    [Fact(DisplayName = "G-N5-11 Gate REFUSES taste with non-empty OperatorOverrideTag ('director-violation')")]
    public void G_N5_11_gate_refuses_operator_override()
    {
        if (!Active) return;
        var a = SignedAnchor();
        var p = SignedPrior();
        var t = Decide(a, p);
        // Re-sign with a non-empty operator override → contract gate must refuse,
        // even though the (re-signed) vector is signature-valid in isolation.
        var withOverride = AadTasteVectorSigner.Sign(t with { OperatorOverrideTag = "operator-pinned-shringara" }, D, E, N);
        AadTasteVectorSigner.Verify(withOverride, E, N).Should().BeTrue($"{Ns}|fixture-resign-failed");
        FluentActions.Invoking(() => AutonomousArtisticDirectorGate.Validate(a, p, withOverride, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.aad|director-violation");
    }

    // ─── G-N5-12 : Charter Rule 13 surveillance ───────────────────────
    [Fact(DisplayName = "G-N5-12 Public surfaces contain no pixel/video/frame substrings")]
    public void G_N5_12_charter_rule_13()
    {
        var surfaces = new[]
        {
            typeof(CharterTasteAnchor),
            typeof(PriorWorkFeatureVector),
            typeof(AadTasteVector),
        };
        foreach (var t in surfaces)
        {
            foreach (var p in t.GetProperties())
            {
                var name = p.Name.ToLowerInvariant();
                name.Should().NotContain("pixel", $"{Ns}|forbidden-pixel-on-{t.Name}");
                name.Should().NotContain("video", $"{Ns}|forbidden-video-on-{t.Name}");
                name.Should().NotContain("frame", $"{Ns}|forbidden-frame-on-{t.Name}");
            }
        }
    }
}
