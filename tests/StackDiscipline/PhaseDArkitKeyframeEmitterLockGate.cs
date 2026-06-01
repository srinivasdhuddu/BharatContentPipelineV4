// Bharat Cinema OS - Phase D3 - ArkitBlendshapeKeyframeEmitter Lock Gate.
//
// Falsifying tests pinning the deterministic phoneme-stream
// → ARKit-blendshape-keyframe-bundle emitter.
//
//   - schema + Ns verbatim;
//   - happy path Assemble → Sign → Verify roundtrip;
//   - byte-identical replay on same inputs;
//   - canonical ordering (TimeMs ASC, Channel ord ASC, Weight ASC)
//     regardless of input ordering;
//   - keyframe count = sum of map-sizes per onset;
//   - keyframe channels strictly a subset of ARKit-52;
//   - tamper refusal on every signed axis;
//   - unsigned receipt verify=false;
//   - unknown viseme + unknown emotion both refused via
//     PhonemeArkitMap (namespaced reason);
//   - empty phoneme + empty emotion streams produce zero keyframes
//     but still sign + verify.
//
// Env flag = "RUN_PHASE_D_KEYFRAMES_LOCK".
// Reason-trace Ns = "phase-d.arkit-keyframes.lock".

namespace StackDiscipline.PhaseD;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Pae.V1;
using Xunit;

public sealed class PhaseDArkitKeyframeEmitterLockGate
{
    public const string Ns      = "phase-d.arkit-keyframes.lock";
    public const string EnvFlag = "RUN_PHASE_D_KEYFRAMES_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string BeatId   = "beat_phd3";
    private const string Nativity = "N13Sanskrit";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static IReadOnlyList<PhonemeOnset> SamplePhonemes() => new[]
    {
        new PhonemeOnset(   0.0, "viseme.rest"),
        new PhonemeOnset( 100.0, "viseme.ai"),
        new PhonemeOnset( 220.0, "viseme.m"),
        new PhonemeOnset( 380.0, "viseme.o"),
        new PhonemeOnset( 510.0, "viseme.i"),
        new PhonemeOnset( 700.0, "viseme.rest"),
    };

    private static IReadOnlyList<EmotionOnset> SampleEmotions() => new[]
    {
        new EmotionOnset(   0.0, "emo.serenity"),
        new EmotionOnset( 350.0, "emo.awe"),
    };

    // -------------------- G-PHD3-1 : schema + Ns --------------------
    [Fact]
    public void G_PHD3_1_schema_and_ns_pinned_verbatim()
    {
        if (!Active) return;
        ArkitBlendshapeKeyframeBundle.SchemaTag.Should().Be("rcos.pae.arkit-keyframes.v1");
        ArkitBlendshapeKeyframeEmitter.Ns.Should().Be("rcos.pae.keyframes");
    }

    // -------------------- G-PHD3-2 : happy roundtrip ----------------
    [Fact]
    public void G_PHD3_2_assemble_sign_verify_roundtrip()
    {
        if (!Active) return;
        var r = ArkitBlendshapeKeyframeEmitter.Sign(
            ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, SamplePhonemes(), SampleEmotions()),
            D, E, N);
        ArkitBlendshapeKeyframeEmitter.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(ArkitBlendshapeKeyframeBundle.SchemaTag);
        r.BeatId.Should().Be(BeatId);
        r.NativityAxisTag.Should().Be(Nativity);
        r.PhonemeCount.Should().Be(6);
        r.EmotionCount.Should().Be(2);
        r.KeyframeCount.Should().Be(r.Keyframes.Count);
        r.KeyframeHashBlake2b.Should().NotBeNullOrEmpty();
        r.SignatureHex.Should().NotBeNullOrEmpty();
    }

    // -------------------- G-PHD3-3 : keyframe count = sum of map sizes
    [Fact]
    public void G_PHD3_3_keyframe_count_equals_sum_of_map_sizes()
    {
        if (!Active) return;
        var phonemes = SamplePhonemes();
        var emotions = SampleEmotions();
        var expected = phonemes.Sum(p => PhonemeArkitMap.MapViseme(p.Label).Count)
                     + emotions.Sum(e => PhonemeArkitMap.MapEmotion(e.Label).Count);
        var r = ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, phonemes, emotions);
        r.KeyframeCount.Should().Be(expected);
        r.Keyframes.Should().HaveCount(expected);
    }

    // -------------------- G-PHD3-4 : all channels in ARKit-52 -------
    [Fact]
    public void G_PHD3_4_every_emitted_channel_is_in_arkit_catalog_and_weight_in_range()
    {
        if (!Active) return;
        var r = ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, SamplePhonemes(), SampleEmotions());
        foreach (var kf in r.Keyframes)
        {
            ArkitBlendshapeCatalog.Contains(kf.Channel).Should().BeTrue($"{Ns}|kf-channel-not-in-arkit|{kf.Channel}");
            kf.Weight.Should().BeInRange(0.0, 1.0, $"{Ns}|kf-weight-out-of-range|{kf.Channel}={kf.Weight}");
            kf.TimeMs.Should().BeGreaterThanOrEqualTo(0.0, $"{Ns}|kf-time-negative|t={kf.TimeMs}");
        }
    }

    // -------------------- G-PHD3-5 : canonical ordering -------------
    [Fact]
    public void G_PHD3_5_canonical_order_time_asc_channel_ord_asc_weight_asc()
    {
        if (!Active) return;
        var r = ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, SamplePhonemes(), SampleEmotions());
        for (int i = 1; i < r.Keyframes.Count; i++)
        {
            var prev = r.Keyframes[i - 1];
            var curr = r.Keyframes[i];
            // (TimeMs ASC, Channel ord ASC, Weight ASC)
            (prev.TimeMs < curr.TimeMs
                || (prev.TimeMs == curr.TimeMs && string.CompareOrdinal(prev.Channel, curr.Channel) < 0)
                || (prev.TimeMs == curr.TimeMs && prev.Channel == curr.Channel && prev.Weight <= curr.Weight)
            ).Should().BeTrue(
                $"{Ns}|kf-not-canonical|i={i}|prev=({prev.TimeMs},{prev.Channel},{prev.Weight})|curr=({curr.TimeMs},{curr.Channel},{curr.Weight})");
        }
    }

    // -------------------- G-PHD3-6 : byte-identical replay ----------
    [Fact]
    public void G_PHD3_6_byte_identical_replay_on_same_inputs()
    {
        if (!Active) return;
        var r1 = ArkitBlendshapeKeyframeEmitter.Sign(
            ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, SamplePhonemes(), SampleEmotions()), D, E, N);
        var r2 = ArkitBlendshapeKeyframeEmitter.Sign(
            ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, SamplePhonemes(), SampleEmotions()), D, E, N);

        r1.KeyframeHashBlake2b.Should().Be(r2.KeyframeHashBlake2b);
        r1.SignatureHex.Should().Be(r2.SignatureHex);
        r1.SourcePhonemeTrackHashBlake2b.Should().Be(r2.SourcePhonemeTrackHashBlake2b);
        r1.SourceEmotionTrackHashBlake2b.Should().Be(r2.SourceEmotionTrackHashBlake2b);
        r1.KeyframeCount.Should().Be(r2.KeyframeCount);
        for (int i = 0; i < r1.Keyframes.Count; i++)
            r1.Keyframes[i].Should().Be(r2.Keyframes[i]);
    }

    // -------------------- G-PHD3-7 : input order invariance ---------
    [Fact]
    public void G_PHD3_7_reordering_input_phonemes_yields_same_canonical_bundle()
    {
        if (!Active) return;
        var ordered = SamplePhonemes();
        var shuffled = ordered.Reverse().ToArray();
        var r1 = ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, ordered, SampleEmotions());
        var r2 = ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, shuffled, SampleEmotions());
        // Keyframe canonical order is the same — source-track hash WILL differ
        // because phoneme-track hash includes the input order, by design.
        r1.Keyframes.Should().Equal(r2.Keyframes);
        r1.SourcePhonemeTrackHashBlake2b.Should().NotBe(r2.SourcePhonemeTrackHashBlake2b);
    }

    // -------------------- G-PHD3-8 : tamper refusal -----------------
    [Fact]
    public void G_PHD3_8_tamper_on_any_signed_axis_breaks_verify()
    {
        if (!Active) return;
        var r = ArkitBlendshapeKeyframeEmitter.Sign(
            ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, SamplePhonemes(), SampleEmotions()), D, E, N);

        ArkitBlendshapeKeyframeEmitter.Verify(r with { BeatId = "beat_other" }, E, N).Should().BeFalse();
        ArkitBlendshapeKeyframeEmitter.Verify(r with { NativityAxisTag = "N1Telugu" }, E, N).Should().BeFalse();
        ArkitBlendshapeKeyframeEmitter.Verify(r with { KeyframeCount = r.KeyframeCount + 1 }, E, N).Should().BeFalse();
        ArkitBlendshapeKeyframeEmitter.Verify(r with { PhonemeCount = 999 }, E, N).Should().BeFalse();
        ArkitBlendshapeKeyframeEmitter.Verify(r with { EmotionCount = 999 }, E, N).Should().BeFalse();
        ArkitBlendshapeKeyframeEmitter.Verify(r with { SourcePhonemeTrackHashBlake2b = "DEADBEEF" }, E, N).Should().BeFalse();
        ArkitBlendshapeKeyframeEmitter.Verify(r with { SourceEmotionTrackHashBlake2b = "DEADBEEF" }, E, N).Should().BeFalse();

        // Tamper inside the keyframe list — replace first kf with a different weight.
        var tamperedList = r.Keyframes.ToArray();
        var first = tamperedList[0];
        tamperedList[0] = first with { Weight = first.Weight + 0.001 };
        ArkitBlendshapeKeyframeEmitter.Verify(r with { Keyframes = tamperedList }, E, N).Should().BeFalse();
    }

    // -------------------- G-PHD3-9 : unsigned refused ---------------
    [Fact]
    public void G_PHD3_9_unsigned_bundle_verify_returns_false()
    {
        if (!Active) return;
        var r = ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, SamplePhonemes(), SampleEmotions());
        r.KeyframeHashBlake2b.Should().BeEmpty();
        r.SignatureHex.Should().BeEmpty();
        ArkitBlendshapeKeyframeEmitter.Verify(r, E, N).Should().BeFalse();
    }

    // -------------------- G-PHD3-10 : unknown labels refused --------
    [Fact]
    public void G_PHD3_10_unknown_viseme_or_emotion_refused_via_phoneme_arkit_map()
    {
        if (!Active) return;
        var badPhoneme = new[] { new PhonemeOnset(0.0, "viseme.zzz") };
        FluentActions.Invoking(() => ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, badPhoneme))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.phoneme-arkit*viseme-unknown*viseme.zzz*");

        var badEmotion = new[] { new EmotionOnset(0.0, "emo.zzz") };
        FluentActions.Invoking(() => ArkitBlendshapeKeyframeEmitter.Assemble(
                BeatId, Nativity, Array.Empty<PhonemeOnset>(), badEmotion))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.phoneme-arkit*emotion-unknown*emo.zzz*");
    }

    // -------------------- G-PHD3-11 : malformed onsets refused ------
    [Fact]
    public void G_PHD3_11_malformed_onsets_refused_with_namespaced_reason()
    {
        if (!Active) return;
        FluentActions.Invoking(() => ArkitBlendshapeKeyframeEmitter.Assemble("", Nativity, SamplePhonemes()))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.keyframes*beat-id-empty*");

        FluentActions.Invoking(() => ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, "", SamplePhonemes()))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.keyframes*nativity-axis-empty*");

        var negTime = new[] { new PhonemeOnset(-1.0, "viseme.ai") };
        FluentActions.Invoking(() => ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, negTime))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.keyframes*phoneme-time-non-finite-or-negative*");

        var emptyLabel = new[] { new PhonemeOnset(0.0, "") };
        FluentActions.Invoking(() => ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, emptyLabel))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.keyframes*phoneme-label-empty*");
    }

    // -------------------- G-PHD3-12 : empty streams still sign ------
    [Fact]
    public void G_PHD3_12_empty_phoneme_and_emotion_streams_sign_and_verify_with_zero_keyframes()
    {
        if (!Active) return;
        var r = ArkitBlendshapeKeyframeEmitter.Sign(
            ArkitBlendshapeKeyframeEmitter.Assemble(
                BeatId, Nativity, Array.Empty<PhonemeOnset>(), Array.Empty<EmotionOnset>()),
            D, E, N);
        r.PhonemeCount.Should().Be(0);
        r.EmotionCount.Should().Be(0);
        r.KeyframeCount.Should().Be(0);
        r.Keyframes.Should().BeEmpty();
        ArkitBlendshapeKeyframeEmitter.Verify(r, E, N).Should().BeTrue();
    }

    // -------------------- G-PHD3-13 : viseme.rest -> zero keyframes -
    [Fact]
    public void G_PHD3_13_rest_only_phoneme_stream_yields_zero_keyframes_but_signs()
    {
        if (!Active) return;
        var rest = new[]
        {
            new PhonemeOnset(  0.0, "viseme.rest"),
            new PhonemeOnset(100.0, "viseme.rest"),
            new PhonemeOnset(200.0, "viseme.rest"),
        };
        var r = ArkitBlendshapeKeyframeEmitter.Sign(
            ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, rest), D, E, N);
        r.PhonemeCount.Should().Be(3);
        r.KeyframeCount.Should().Be(0); // viseme.rest is empty by D2 G-PHD2-4
        ArkitBlendshapeKeyframeEmitter.Verify(r, E, N).Should().BeTrue();
    }
}
