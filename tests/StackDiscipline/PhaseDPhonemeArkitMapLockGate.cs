// Bharat Cinema OS - Phase D2 - PhonemeArkitMap Lock Gate.
//
// Falsifying tests pinning the deterministic phoneme→ARKit
// weighted map. Pins schema/Ns verbatim; coverage (12+8); domain
// (every weight key is a real ARKit-52 channel); range ([0,1]);
// shape-correctness per symbol; unknown-symbol refusal with
// namespaced reasons; canonical-JSON determinism; Blake2b hash
// byte-identity across repeated calls.
//
// Env flag = "RUN_PHASE_D_PHONEME_MAP_LOCK".
// Reason-trace Ns = "phase-d.phoneme-arkit-map.lock".

namespace StackDiscipline.PhaseD;

using System;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using Xunit;

public sealed class PhaseDPhonemeArkitMapLockGate
{
    public const string Ns      = "phase-d.phoneme-arkit-map.lock";
    public const string EnvFlag = "RUN_PHASE_D_PHONEME_MAP_LOCK";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    // -------------------- G-PHD2-1 : schema + Ns verbatim -----------
    [Fact]
    public void G_PHD2_1_schema_and_ns_pinned_verbatim()
    {
        if (!Active) return;
        PhonemeArkitMap.Schema.Should().Be("rcos.pae.phoneme-arkit.v1");
        PhonemeArkitMap.Ns.Should().Be("rcos.pae.phoneme-arkit");
    }

    // -------------------- G-PHD2-2 : full coverage 12 + 8 -----------
    [Fact]
    public void G_PHD2_2_every_viseme_and_every_emotion_in_old_catalog_is_mapped()
    {
        if (!Active) return;
        PhonemeArkitMap.SupportedVisemes.Should().HaveCount(HumanoidShapeKeyCatalog.Visemes.Length);
        PhonemeArkitMap.SupportedEmotions.Should().HaveCount(HumanoidShapeKeyCatalog.Emotions.Length);

        foreach (var v in HumanoidShapeKeyCatalog.Visemes)
            PhonemeArkitMap.SupportedVisemes.Should().Contain(v, $"{Ns}|viseme-not-mapped|{v}");
        foreach (var e in HumanoidShapeKeyCatalog.Emotions)
            PhonemeArkitMap.SupportedEmotions.Should().Contain(e, $"{Ns}|emotion-not-mapped|{e}");
    }

    // -------------------- G-PHD2-3 : domain = ARKit-52 only ---------
    [Fact]
    public void G_PHD2_3_every_target_channel_is_in_arkit_catalog_and_weight_in_range()
    {
        if (!Active) return;
        foreach (var v in PhonemeArkitMap.SupportedVisemes)
            foreach (var (ch, w) in PhonemeArkitMap.MapViseme(v))
            {
                ArkitBlendshapeCatalog.Contains(ch).Should().BeTrue($"{Ns}|viseme-{v}-channel-not-in-arkit|{ch}");
                w.Should().BeInRange(0.0, 1.0, $"{Ns}|viseme-{v}-weight-out-of-range|{ch}={w}");
            }
        foreach (var e in PhonemeArkitMap.SupportedEmotions)
            foreach (var (ch, w) in PhonemeArkitMap.MapEmotion(e))
            {
                ArkitBlendshapeCatalog.Contains(ch).Should().BeTrue($"{Ns}|emotion-{e}-channel-not-in-arkit|{ch}");
                w.Should().BeInRange(0.0, 1.0, $"{Ns}|emotion-{e}-weight-out-of-range|{ch}={w}");
            }
    }

    // -------------------- G-PHD2-4 : viseme.rest is neutral ---------
    [Fact]
    public void G_PHD2_4_viseme_rest_drives_zero_channels()
    {
        if (!Active) return;
        PhonemeArkitMap.MapViseme("viseme.rest").Should().BeEmpty(
            $"{Ns}|rest-must-be-neutral");
    }

    // -------------------- G-PHD2-5 : viseme shape correctness -------
    [Fact]
    public void G_PHD2_5_viseme_shapes_match_preston_blair_phonetics()
    {
        if (!Active) return;
        // /m b p/ — lips together: mouthClose dominant + press.
        var m = PhonemeArkitMap.MapViseme("viseme.m");
        m.Should().ContainKey("mouthClose");
        m["mouthClose"].Should().BeGreaterThan(0.5);
        m.Should().ContainKey("mouthPressLeft").And.ContainKey("mouthPressRight");
        m.Should().NotContainKey("jawOpen", $"{Ns}|m-must-not-open-jaw");

        // /oʊ/ — rounded: pucker + funnel.
        var o = PhonemeArkitMap.MapViseme("viseme.o");
        o.Should().ContainKey("mouthFunnel").And.ContainKey("mouthPucker");
        o["mouthFunnel"].Should().BeGreaterThan(0.0);
        o["mouthPucker"].Should().BeGreaterThan(0.0);

        // /aɪ/ — open: jawOpen dominant.
        var ai = PhonemeArkitMap.MapViseme("viseme.ai");
        ai.Should().ContainKey("jawOpen");
        ai["jawOpen"].Should().BeGreaterThan(0.5);

        // /i/ — smile-wide.
        var i = PhonemeArkitMap.MapViseme("viseme.i");
        i.Should().ContainKey("mouthSmileLeft").And.ContainKey("mouthSmileRight");

        // /f v/ — lower-lip teeth.
        var f = PhonemeArkitMap.MapViseme("viseme.f");
        f.Should().ContainKey("mouthLowerDownLeft").And.ContainKey("mouthLowerDownRight");
    }

    // -------------------- G-PHD2-6 : emotion shape correctness ------
    [Fact]
    public void G_PHD2_6_emotion_shapes_match_facs_intuition()
    {
        if (!Active) return;
        var joy = PhonemeArkitMap.MapEmotion("emo.joy");
        joy.Should().ContainKey("mouthSmileLeft").And.ContainKey("mouthSmileRight");
        joy["mouthSmileLeft"].Should().BeGreaterThan(0.5);

        var grief = PhonemeArkitMap.MapEmotion("emo.grief");
        grief.Should().ContainKey("mouthFrownLeft").And.ContainKey("mouthFrownRight");
        grief.Should().ContainKey("browInnerUp");

        var awe = PhonemeArkitMap.MapEmotion("emo.awe");
        awe.Should().ContainKey("eyeWideLeft").And.ContainKey("eyeWideRight");
        awe.Should().ContainKey("browOuterUpLeft").And.ContainKey("browOuterUpRight");
        awe["jawOpen"].Should().BeGreaterThan(0.0);

        var fear = PhonemeArkitMap.MapEmotion("emo.fear");
        fear["eyeWideLeft"].Should().BeGreaterThan(0.5);
        fear.Should().ContainKey("browInnerUp");

        var anger = PhonemeArkitMap.MapEmotion("emo.anger");
        anger.Should().ContainKey("browDownLeft").And.ContainKey("browDownRight");
        anger["browDownLeft"].Should().BeGreaterThan(0.5);
        anger.Should().ContainKey("noseSneerLeft").And.ContainKey("noseSneerRight");

        var det = PhonemeArkitMap.MapEmotion("emo.determination");
        det.Should().ContainKey("jawForward");
        det.Should().ContainKey("mouthPressLeft").And.ContainKey("mouthPressRight");

        var won = PhonemeArkitMap.MapEmotion("emo.wonder");
        won.Should().ContainKey("eyeWideLeft").And.ContainKey("eyeWideRight");
        won.Should().ContainKey("browInnerUp");

        var ser = PhonemeArkitMap.MapEmotion("emo.serenity");
        ser.Should().ContainKey("mouthSmileLeft").And.ContainKey("mouthSmileRight");
        ser["mouthSmileLeft"].Should().BeLessThan(0.5, $"{Ns}|serenity-must-be-subtle");
    }

    // -------------------- G-PHD2-7 : unknown symbol refusal ---------
    [Fact]
    public void G_PHD2_7_unknown_phoneme_or_emotion_refused_with_namespaced_reason()
    {
        if (!Active) return;
        FluentActions.Invoking(() => PhonemeArkitMap.MapViseme(""))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.phoneme-arkit*viseme-unknown*");
        FluentActions.Invoking(() => PhonemeArkitMap.MapViseme("viseme.zzz"))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.phoneme-arkit*viseme-unknown*viseme.zzz*");
        FluentActions.Invoking(() => PhonemeArkitMap.MapViseme("emo.joy"))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.phoneme-arkit*viseme-unknown*emo.joy*");

        FluentActions.Invoking(() => PhonemeArkitMap.MapEmotion(""))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.phoneme-arkit*emotion-unknown*");
        FluentActions.Invoking(() => PhonemeArkitMap.MapEmotion("emo.zzz"))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.phoneme-arkit*emotion-unknown*emo.zzz*");
        FluentActions.Invoking(() => PhonemeArkitMap.MapEmotion("viseme.ai"))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.phoneme-arkit*emotion-unknown*viseme.ai*");
    }

    // -------------------- G-PHD2-8 : canonical JSON determinism -----
    [Fact]
    public void G_PHD2_8_canonical_json_and_hash_are_byte_identical_across_calls()
    {
        if (!Active) return;
        var j1 = PhonemeArkitMap.ToCanonicalJson();
        var j2 = PhonemeArkitMap.ToCanonicalJson();
        j1.Should().Be(j2);
        // Sanity: schema + a viseme + an emotion present in JSON.
        j1.Should().Contain("\"schema\":\"rcos.pae.phoneme-arkit.v1\"");
        j1.Should().Contain("\"viseme.m\"");
        j1.Should().Contain("\"emo.joy\"");

        var h1 = PhonemeArkitMap.CanonicalHashBlake2b();
        var h2 = PhonemeArkitMap.CanonicalHashBlake2b();
        h1.Should().Be(h2);
        h1.Should().HaveLength(64); // 32 bytes hex
        h1.Should().MatchRegex("^[0-9A-F]{64}$");
    }

    // -------------------- G-PHD2-9 : keys ordinal-sorted in JSON ----
    [Fact]
    public void G_PHD2_9_canonical_json_keys_are_ordinal_sorted_at_every_level()
    {
        if (!Active) return;
        var j = PhonemeArkitMap.ToCanonicalJson();
        // visemes block: keys appear in ordinal-sorted order.
        // "viseme.ai" < "viseme.b" < "viseme.ch" < "viseme.e" < ...
        var aiIdx = j.IndexOf("\"viseme.ai\"", StringComparison.Ordinal);
        var bIdx  = j.IndexOf("\"viseme.b\"",  StringComparison.Ordinal);
        var chIdx = j.IndexOf("\"viseme.ch\"", StringComparison.Ordinal);
        var eIdx  = j.IndexOf("\"viseme.e\"",  StringComparison.Ordinal);
        aiIdx.Should().BeGreaterThan(0);
        (aiIdx < bIdx && bIdx < chIdx && chIdx < eIdx).Should().BeTrue($"{Ns}|viseme-keys-not-ordinal-sorted");

        // emotions block: emo.anger < emo.awe < emo.determination ...
        var angIdx = j.IndexOf("\"emo.anger\"",         StringComparison.Ordinal);
        var aweIdx = j.IndexOf("\"emo.awe\"",           StringComparison.Ordinal);
        var detIdx = j.IndexOf("\"emo.determination\"", StringComparison.Ordinal);
        (angIdx > 0 && angIdx < aweIdx && aweIdx < detIdx).Should().BeTrue($"{Ns}|emotion-keys-not-ordinal-sorted");
    }
}
