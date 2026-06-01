// Bharat Cinema OS - Phase D5.4 - BSE score-mix orchestrator gate.
//
// Pins the deterministic CONTRACT of BseScoreOrchestrator:
//
//   - Ns + schema + locked raga/tala presets;
//   - SR×duration sample-count math;
//   - byte-identical replay across calls;
//   - changing any axis of (raga, tala, tempo, duration, SR, seed)
//     changes the final mix hash;
//   - melody-only and drum-only stems are NEITHER zero NOR equal
//     to the final mix (orchestrator actually mixes);
//   - swapping raga but keeping tala identical changes melody-stem
//     hash but NOT drum-stem hash;
//   - swapping tala but keeping raga identical changes drum-stem
//     hash but NOT melody-stem hash;
//   - bytes ↔ receipt cryptographic binding;
//   - signed receipt Verify roundtrip + unsigned refused;
//   - tamper refusal on every signed axis;
//   - malformed args refused with namespaced reason.
//
// Env flag = "RUN_PHASE_D_BSE_SCORE_LOCK".
// Reason-trace Ns = "phase-d.bse-score.lock".

namespace StackDiscipline.PhaseD;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Bse.V1;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

public sealed class PhaseDBseScoreLockGate
{
    public const string Ns      = "phase-d.bse-score.lock";
    public const string EnvFlag = "RUN_PHASE_D_BSE_SCORE_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // Frozen witness fixtures.
    private const string Raga            = "yaman";
    private const string Tala            = "teentaal";
    private const double TempoBpm        = 120.0;
    private const double DurationSeconds = 2.0;
    private const int    SampleRateHz    = 48000;
    private const long   Seed            = 4242L;

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    // -------------------- G-PHD5_4-1 : Ns + schema + presets ------
    [Fact]
    public void G_PHD5_4_1_namespaces_schema_and_presets_pinned()
    {
        if (!Active) return;
        BseScoreOrchestrator.Ns.Should().Be("rcos.bse.score.mix");
        BseScoreMix.SchemaTag.Should().Be("rcos.bse.score.mix.v1");
        BseScoreOrchestrator.SwaraCountFor("yaman").Should().Be(7);
        BseScoreOrchestrator.SwaraCountFor("bhairavi").Should().Be(7);
        BseScoreOrchestrator.TalaCycleLength("teentaal").Should().Be(16);
        BseScoreOrchestrator.TalaCycleLength("roopak").Should().Be(7);
    }

    // -------------------- G-PHD5_4-2 : sample-count math -----------
    [Fact]
    public void G_PHD5_4_2_sample_count_equals_round_SR_times_duration()
    {
        if (!Active) return;
        var r = BseScoreOrchestrator.Render(Raga, Tala, TempoBpm, DurationSeconds, SampleRateHz, Seed);
        int expected = (int)Math.Round(SampleRateHz * DurationSeconds, MidpointRounding.AwayFromZero);
        r.SampleCount.Should().Be(expected);
        r.PcmByteLength.Should().Be(expected * 2L);
    }

    // -------------------- G-PHD5_4-3 : byte-identical replay -------
    [Fact]
    public void G_PHD5_4_3_byte_identical_replay_for_same_inputs()
    {
        if (!Active) return;
        var (ra, pa) = BseScoreOrchestrator.Bundle(Raga, Tala, TempoBpm, DurationSeconds, SampleRateHz, Seed);
        var (rb, pb) = BseScoreOrchestrator.Bundle(Raga, Tala, TempoBpm, DurationSeconds, SampleRateHz, Seed);
        pa.Should().Equal(pb);
        ra.PcmBytesHashBlake2b.Should().Be(rb.PcmBytesHashBlake2b);
        ra.MelodyStemHashBlake2b.Should().Be(rb.MelodyStemHashBlake2b);
        ra.DrumStemHashBlake2b.Should().Be(rb.DrumStemHashBlake2b);
    }

    // -------------------- G-PHD5_4-4 : every axis changes final ----
    [Fact]
    public void G_PHD5_4_4_changing_any_axis_changes_final_mix_hash()
    {
        if (!Active) return;
        string H(string raga, string tala, double bpm, double dur, int sr, long seed)
            => BseScoreOrchestrator.Render(raga, tala, bpm, dur, sr, seed).PcmBytesHashBlake2b;

        var baseline = H(Raga, Tala, TempoBpm, DurationSeconds, SampleRateHz, Seed);
        H("bhairavi", Tala,       TempoBpm,       DurationSeconds, SampleRateHz, Seed).Should().NotBe(baseline);
        H(Raga,       "roopak",   TempoBpm,       DurationSeconds, SampleRateHz, Seed).Should().NotBe(baseline);
        H(Raga,       Tala,       TempoBpm + 20.0, DurationSeconds, SampleRateHz, Seed).Should().NotBe(baseline);
        H(Raga,       Tala,       TempoBpm,       DurationSeconds + 0.25, SampleRateHz, Seed).Should().NotBe(baseline);
        H(Raga,       Tala,       TempoBpm,       DurationSeconds, 44100,       Seed).Should().NotBe(baseline);
        H(Raga,       Tala,       TempoBpm,       DurationSeconds, SampleRateHz, Seed + 1).Should().NotBe(baseline);
    }

    // -------------------- G-PHD5_4-5 : actually mixes -------------
    [Fact]
    public void G_PHD5_4_5_stems_are_nonempty_and_differ_from_final_mix()
    {
        if (!Active) return;
        var r = BseScoreOrchestrator.Render(Raga, Tala, TempoBpm, DurationSeconds, SampleRateHz, Seed);

        r.NoteCount.Should().BeGreaterThan(0);
        r.BeatCount.Should().BeGreaterThan(0);

        // Neither stem hash should equal the all-zero PCM hash.
        var zeroPcm = new byte[r.SampleCount * 2];
        var zeroHash = Convert.ToHexString(Blake2bHash.Hash(zeroPcm, 32).Digest);
        r.MelodyStemHashBlake2b.Should().NotBe(zeroHash, $"{Ns}|melody-stem-silent");
        r.DrumStemHashBlake2b.Should().NotBe(zeroHash,   $"{Ns}|drum-stem-silent");

        // Stems and final mix must all be distinct hashes.
        r.MelodyStemHashBlake2b.Should().NotBe(r.DrumStemHashBlake2b);
        r.MelodyStemHashBlake2b.Should().NotBe(r.PcmBytesHashBlake2b);
        r.DrumStemHashBlake2b.Should().NotBe(r.PcmBytesHashBlake2b);
    }

    // -------------------- G-PHD5_4-6 : raga-only changes melody ---
    [Fact]
    public void G_PHD5_4_6_swapping_raga_changes_melody_stem_only()
    {
        if (!Active) return;
        var a = BseScoreOrchestrator.Render("yaman",    Tala, TempoBpm, DurationSeconds, SampleRateHz, Seed);
        var b = BseScoreOrchestrator.Render("bhairavi", Tala, TempoBpm, DurationSeconds, SampleRateHz, Seed);
        a.MelodyStemHashBlake2b.Should().NotBe(b.MelodyStemHashBlake2b,
            $"{Ns}|raga-swap-did-not-change-melody");
        a.DrumStemHashBlake2b.Should().Be(b.DrumStemHashBlake2b,
            $"{Ns}|raga-swap-leaked-into-drum-stem");
    }

    // -------------------- G-PHD5_4-7 : tala-only changes drum -----
    [Fact]
    public void G_PHD5_4_7_swapping_tala_changes_drum_stem_only()
    {
        if (!Active) return;
        var a = BseScoreOrchestrator.Render(Raga, "teentaal", TempoBpm, DurationSeconds, SampleRateHz, Seed);
        var b = BseScoreOrchestrator.Render(Raga, "roopak",   TempoBpm, DurationSeconds, SampleRateHz, Seed);
        a.DrumStemHashBlake2b.Should().NotBe(b.DrumStemHashBlake2b,
            $"{Ns}|tala-swap-did-not-change-drum");
        a.MelodyStemHashBlake2b.Should().Be(b.MelodyStemHashBlake2b,
            $"{Ns}|tala-swap-leaked-into-melody-stem");
    }

    // -------------------- G-PHD5_4-8 : bytes ↔ receipt + sign ----
    [Fact]
    public void G_PHD5_4_8_bundle_pcm_hash_matches_bytes_and_sign_verify_roundtrip()
    {
        if (!Active) return;
        var (r, pcm) = BseScoreOrchestrator.Bundle(Raga, Tala, TempoBpm, DurationSeconds, SampleRateHz, Seed);
        r.Schema.Should().Be(BseScoreMix.SchemaTag);
        r.PcmByteLength.Should().Be(pcm.LongLength);
        r.PcmBytesHashBlake2b.Should().Be(Convert.ToHexString(Blake2bHash.Hash(pcm, 32).Digest));

        var signed = BseScoreOrchestrator.Sign(r, D, E, N);
        signed.ReceiptHashBlake2b.Should().NotBeEmpty();
        signed.SignatureHex.Should().NotBeEmpty();
        BseScoreOrchestrator.Verify(signed, E, N).Should().BeTrue();
        BseScoreOrchestrator.Verify(r,      E, N).Should().BeFalse();
    }

    // -------------------- G-PHD5_4-9 : tamper refusal --------------
    [Fact]
    public void G_PHD5_4_9_tamper_on_any_signed_axis_breaks_verify()
    {
        if (!Active) return;
        var r0 = BseScoreOrchestrator.Render(Raga, Tala, TempoBpm, DurationSeconds, SampleRateHz, Seed);
        var s = BseScoreOrchestrator.Sign(r0, D, E, N);

        BseScoreOrchestrator.Verify(s with { RagaTag = "bhairavi" },                   E, N).Should().BeFalse();
        BseScoreOrchestrator.Verify(s with { TalaTag = "roopak" },                     E, N).Should().BeFalse();
        BseScoreOrchestrator.Verify(s with { TempoBpm = TempoBpm + 1.0 },              E, N).Should().BeFalse();
        BseScoreOrchestrator.Verify(s with { DurationSeconds = DurationSeconds + 0.1 },E, N).Should().BeFalse();
        BseScoreOrchestrator.Verify(s with { SampleRateHz = 44100 },                   E, N).Should().BeFalse();
        BseScoreOrchestrator.Verify(s with { Seed = Seed + 1 },                        E, N).Should().BeFalse();
        BseScoreOrchestrator.Verify(s with { NoteCount = s.NoteCount + 1 },            E, N).Should().BeFalse();
        BseScoreOrchestrator.Verify(s with { BeatCount = s.BeatCount + 1 },            E, N).Should().BeFalse();
        BseScoreOrchestrator.Verify(s with { MelodyStemHashBlake2b = "DEADBEEF" },     E, N).Should().BeFalse();
        BseScoreOrchestrator.Verify(s with { DrumStemHashBlake2b   = "DEADBEEF" },     E, N).Should().BeFalse();
        BseScoreOrchestrator.Verify(s with { PcmBytesHashBlake2b   = "DEADBEEF" },     E, N).Should().BeFalse();
    }

    // -------------------- G-PHD5_4-10 : malformed args refused -----
    [Fact]
    public void G_PHD5_4_10_malformed_args_refused_with_namespaced_reason()
    {
        if (!Active) return;
        FluentActions.Invoking(() => BseScoreOrchestrator.Render("", Tala, TempoBpm, DurationSeconds, SampleRateHz, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.score.mix*raga-tag-empty*");

        FluentActions.Invoking(() => BseScoreOrchestrator.Render(Raga, "", TempoBpm, DurationSeconds, SampleRateHz, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.score.mix*tala-tag-empty*");

        FluentActions.Invoking(() => BseScoreOrchestrator.Render("malkauns", Tala, TempoBpm, DurationSeconds, SampleRateHz, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.score.mix*unknown-raga*malkauns*");

        FluentActions.Invoking(() => BseScoreOrchestrator.Render(Raga, "ektaal", TempoBpm, DurationSeconds, SampleRateHz, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.score.mix*unknown-tala*ektaal*");

        FluentActions.Invoking(() => BseScoreOrchestrator.Render(Raga, Tala, 10.0, DurationSeconds, SampleRateHz, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.score.mix*tempo-out-of-range*");

        FluentActions.Invoking(() => BseScoreOrchestrator.Render(Raga, Tala, TempoBpm, 0.1, SampleRateHz, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.score.mix*duration-out-of-range*");

        FluentActions.Invoking(() => BseScoreOrchestrator.Render(Raga, Tala, TempoBpm, DurationSeconds, 4000, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.score.mix*sample-rate-out-of-range*");
    }
}
