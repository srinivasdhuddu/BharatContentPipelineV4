// Bharat Cinema OS · N7 · Waveguide Synth Lock Gate.
//
// Rung N7. Plan: src/MyBrotherMemory/N7_LOCKED_PLAN_2026_05_24.md.
// Source: AIM §17 + TASK_PHYSICAL_INSTRUMENT_WAVEGUIDES.md.
// Env: RUN_N7_LOCK=1. Ns: "n7.waveguide.lock".

namespace StackDiscipline.N7;

using System;
using System.Globalization;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Aad.V1.Director;
using SharedLibrary.Intelligence.Bse.V1.Conductor;
using SharedLibrary.Intelligence.Bse.V1.Waveguide;
using Xunit;

public sealed class WaveguideSynthLockGate
{
    public const string Ns      = "n7.waveguide.lock";
    public const string EnvFlag = "RUN_N7_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string AnchorBody = "{\"motif\":\"warm-hero\"}";
    private const string PriorCsv   = "film_count,3;rasa_mode,karuna";
    private const string BeatHash   = "1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a";
    private const string AttnHash   = "2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b";
    private const string BeatsHash  = "3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c";
    private const string BeatsCsv   = "0,500,1000";
    private const string SceneNode  = "scene/intro/01";
    private const long   SeedScore  = 4242L;
    private const long   SeedRender = 7777L;
    private const string ParamsBody = "{\"stringDamping\":0.5,\"excitationGainBp\":7500}";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static AadTasteVector SignedTaste(string dominantRasa = "karuna")
    {
        var axes = AadTasteVector.RasaAxes;
        var parts = new string[axes.Count];
        for (var i = 0; i < axes.Count; i++)
            parts[i] = axes[i] + ":" + (axes[i] == dominantRasa ? 9006 : 142).ToString(CultureInfo.InvariantCulture);
        var rasaCsv = string.Join(",", parts);

        var anchor = CharterTasteAnchorSigner.Sign(CharterTasteAnchorSigner.Assemble(AnchorBody), D, E, N);
        var prior  = PriorWorkFeatureVectorSigner.Sign(PriorWorkFeatureVectorSigner.Assemble(3, PriorCsv), D, E, N);
        var unsigned = AadTasteVectorSigner.Assemble(
            anchorHashBlake2b:       anchor.AnchorHashBlake2b,
            priorFeatureHashBlake2b: prior.PriorFeatureHashBlake2b,
            beatHashBlake2b:         BeatHash,
            seed:                    SeedScore,
            rasaWeightsCsv:          rasaCsv,
            rhythmBiasMilli:         0,
            lightingMotifTag:        AadTasteVector.LightingMotifs[0],
            paletteSkewLabMilli:     "L:0,a:0,b:0",
            visemeRestraintBp:       5000,
            operatorOverrideTag:     "");
        return AadTasteVectorSigner.Sign(unsigned, D, E, N);
    }

    private static BseScoreBundle SignedScore(string beatsCsv = BeatsCsv, string dominantRasa = "karuna")
    {
        var grammar = RasaRagaGrammarSigner.Sign(
            RasaRagaGrammarSigner.Assemble(RasaRagaGrammarSigner.CanonicalBodyV0), D, E, N);
        var taste = SignedTaste(dominantRasa);
        return BseScoreBundleSigner.Sign(
            BseConductor.Compose(grammar, taste, AttnHash, beatsCsv, BeatsHash, SceneNode, SeedScore),
            D, E, N);
    }

    private static WaveguideParams SignedParams(string tag = WaveguideInstrumentTag.Sitar) =>
        WaveguideParamsSigner.Sign(
            WaveguideParamsSigner.Assemble(tag, WaveguideParamsSigner.SampleRate48k, 1, ParamsBody),
            D, E, N);

    private static PcmBundle RenderAndSign(BseScoreBundle score, WaveguideParams parameters, long seed = SeedRender) =>
        PcmBundleSigner.Sign(WaveguideSynth.Render(score, parameters, SceneNode, seed), D, E, N);

    // ─── G-N7-1 : pins ────────────────────────────────────────────────
    [Fact(DisplayName = "G-N7-1 namespaces + schema tags + catalogue + Implemented pinned")]
    public void G_N7_1_pins()
    {
        EnvFlag.Should().Be("RUN_N7_LOCK");
        Ns.Should().Be("n7.waveguide.lock");

        WaveguideParams.SchemaTag.Should().Be("cinema.bse.waveguide.params.v1");
        PcmBundle.SchemaTag.Should().Be("cinema.bse.pcm.v1");

        WaveguideParamsSigner.Ns.Should().Be("cinema.bse.waveguide.params");
        PcmBundleSigner.Ns.Should().Be("cinema.bse.pcm");
        WaveguideSynth.Ns.Should().Be("cinema.bse.waveguide");
        WaveguideSynthGate.Ns.Should().Be("cinema.bse.waveguide.gate");

        WaveguideInstrumentTag.Catalogue.Count.Should().Be(6, $"{Ns}|catalogue-size-drift");
        WaveguideInstrumentTag.Implemented.Should().ContainSingle().Which.Should().Be("bse-sitar-v0");
    }

    // ─── G-N7-2 : Params roundtrip ────────────────────────────────────
    [Fact(DisplayName = "G-N7-2 WaveguideParamsSigner sign+verify roundtrip green")]
    public void G_N7_2_params_roundtrip()
    {
        if (!Active) return;
        var p = SignedParams();
        p.ParamsHashBlake2b.Should().NotBeNullOrEmpty();
        WaveguideParamsSigner.Verify(p, E, N).Should().BeTrue($"{Ns}|params-verify-failed");
    }

    // ─── G-N7-3 : PCM bundle roundtrip (hand-built) ───────────────────
    [Fact(DisplayName = "G-N7-3 PcmBundleSigner sign+verify roundtrip on a hand-built bundle")]
    public void G_N7_3_bundle_roundtrip()
    {
        if (!Active) return;
        var b = PcmBundleSigner.Sign(
            PcmBundleSigner.Assemble(
                sceneNodeId:       SceneNode,
                scoreHashBlake2b:  "AA",
                paramsHashBlake2b: "BB",
                instrumentTag:     WaveguideInstrumentTag.Sitar,
                sampleRate:        48000,
                channelCount:      1,
                sampleCount:       48000,
                seed:              1L,
                pcmHashBlake2b:    "CC"),
            D, E, N);
        PcmBundleSigner.Verify(b, E, N).Should().BeTrue($"{Ns}|pcm-bundle-verify-failed");
    }

    // ─── G-N7-4 : Render binds score + params + scene + seed ──────────
    [Fact(DisplayName = "G-N7-4 Render produces verifiable PCM bundle byte-bound to inputs")]
    public void G_N7_4_render_binds()
    {
        if (!Active) return;
        var score = SignedScore();
        var prms  = SignedParams();
        var pcm   = RenderAndSign(score, prms);

        pcm.ScoreHashBlake2b.Should().Be(score.BundleHashBlake2b);
        pcm.ParamsHashBlake2b.Should().Be(prms.ParamsHashBlake2b);
        pcm.InstrumentTag.Should().Be(prms.InstrumentTag);
        pcm.SampleRate.Should().Be(prms.SampleRate);
        pcm.ChannelCount.Should().Be(prms.ChannelCount);
        pcm.Seed.Should().Be(SeedRender);
        pcm.SceneNodeId.Should().Be(SceneNode);
        PcmBundleSigner.Verify(pcm, E, N).Should().BeTrue($"{Ns}|pcm-bundle-sig-failed");
    }

    // ─── G-N7-5 : Determinism (G-WG1) ─────────────────────────────────
    [Fact(DisplayName = "G-N7-5 Determinism: same (score, params, seed) → identical PcmHash + BundleHash")]
    public void G_N7_5_determinism()
    {
        if (!Active) return;
        var score = SignedScore();
        var prms  = SignedParams();
        var a     = RenderAndSign(score, prms);
        var b     = RenderAndSign(score, prms);
        a.PcmHashBlake2b.Should().Be(b.PcmHashBlake2b, $"{Ns}|pcm-non-deterministic");
        a.BundleHashBlake2b.Should().Be(b.BundleHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    // ─── G-N7-6 : Seed counterfactual ─────────────────────────────────
    [Fact(DisplayName = "G-N7-6 Counterfactual: flipping Seed changes PcmHashBlake2b")]
    public void G_N7_6_seed_counterfactual()
    {
        if (!Active) return;
        var score = SignedScore();
        var prms  = SignedParams();
        var a = RenderAndSign(score, prms, seed: 100);
        var b = RenderAndSign(score, prms, seed: 200);
        a.PcmHashBlake2b.Should().NotBe(b.PcmHashBlake2b, $"{Ns}|seed-not-affecting-pcm");
    }

    // ─── G-N7-7 : Score counterfactual ────────────────────────────────
    [Fact(DisplayName = "G-N7-7 Counterfactual: a different score changes PcmHashBlake2b")]
    public void G_N7_7_score_counterfactual()
    {
        if (!Active) return;
        var prms = SignedParams();
        var s1 = SignedScore(beatsCsv: "0,500,1000");
        var s2 = SignedScore(beatsCsv: "0,400,900");
        var a = RenderAndSign(s1, prms);
        var b = RenderAndSign(s2, prms);
        a.PcmHashBlake2b.Should().NotBe(b.PcmHashBlake2b, $"{Ns}|score-not-affecting-pcm");
    }

    // ─── G-N7-8 : SampleCount integrity ───────────────────────────────
    [Fact(DisplayName = "G-N7-8 SampleCount equals ceil(maxEndTickMilli * sampleRate / 1000)")]
    public void G_N7_8_sample_count_integrity()
    {
        if (!Active) return;
        var score = SignedScore();
        var prms  = SignedParams();
        var pcm   = RenderAndSign(score, prms);

        BseScoreBundleSigner.TryParseEvents(score.ScoreEventsCanonicalCsv, out var events).Should().BeTrue();
        var maxEnd = 0;
        foreach (var ev in events)
        {
            var end = ev.StartTickMilli + ev.DurationMilli;
            if (end > maxEnd) maxEnd = end;
        }
        var expected = (int)(((long)maxEnd * prms.SampleRate + 999) / 1000);
        pcm.SampleCount.Should().Be(expected, $"{Ns}|sample-count-formula-drift");
        pcm.SampleCount.Should().BeGreaterThan(0);
    }

    // ─── G-N7-9 : Gate refuses tampered params ────────────────────────
    [Fact(DisplayName = "G-N7-9 Gate REFUSES tampered params ('waveguide-violation')")]
    public void G_N7_9_gate_refuses_tampered_params()
    {
        if (!Active) return;
        var score = SignedScore();
        var prms  = SignedParams();
        var pcm   = RenderAndSign(score, prms);
        var tampered = prms with { ParamsBodyJson = prms.ParamsBodyJson.Replace("0.5", "0.6") };
        FluentActions.Invoking(() => WaveguideSynthGate.Validate(score, tampered, pcm, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.bse.waveguide|waveguide-violation");
    }

    // ─── G-N7-10 : Gate refuses foreign-score binding ─────────────────
    [Fact(DisplayName = "G-N7-10 Gate REFUSES PCM bundle bound to a DIFFERENT score")]
    public void G_N7_10_gate_refuses_foreign_score()
    {
        if (!Active) return;
        var prms = SignedParams();
        var s1   = SignedScore(beatsCsv: "0,500,1000");
        var s2   = SignedScore(beatsCsv: "0,400,900");
        var pcm  = RenderAndSign(s1, prms);
        FluentActions.Invoking(() => WaveguideSynthGate.Validate(s2, prms, pcm, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.bse.waveguide|waveguide-violation");
    }

    // ─── G-N7-11 : Gate refuses PCM hash that doesn't reproduce ───────
    [Fact(DisplayName = "G-N7-11 Gate REFUSES bundle whose PcmHash does not reproduce on re-render")]
    public void G_N7_11_gate_refuses_non_reproducing_pcm()
    {
        if (!Active) return;
        var score = SignedScore();
        var prms  = SignedParams();
        var pcm   = RenderAndSign(score, prms);
        // Mutate PcmHash and re-sign so signature itself verifies, but hash is wrong.
        var fakeHash = new string('A', 64);
        var mutated = PcmBundleSigner.Sign(pcm with { PcmHashBlake2b = fakeHash }, D, E, N);
        PcmBundleSigner.Verify(mutated, E, N).Should().BeTrue($"{Ns}|fixture-resign-failed");
        FluentActions.Invoking(() => WaveguideSynthGate.Validate(score, prms, mutated, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.bse.waveguide|waveguide-violation");
    }

    // ─── G-N7-12 : Charter Rule 13 surveillance ───────────────────────
    [Fact(DisplayName = "G-N7-12 Public surfaces contain no pixel/video/frame substrings")]
    public void G_N7_12_charter_rule_13()
    {
        var surfaces = new[]
        {
            typeof(WaveguideParams),
            typeof(PcmBundle),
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
