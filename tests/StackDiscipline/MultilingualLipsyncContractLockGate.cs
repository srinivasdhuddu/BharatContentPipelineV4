// Bharat Cinema OS · Tier 4.7 · MultilingualLipsync lock gate.
//
// Env: RUN_LIPSYNC_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Lipsync.V1;
using Xunit;

namespace StackDiscipline.LipsyncLockGate;

public sealed class MultilingualLipsyncContractLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_LIPSYNC_LOCK") == "1";

    private static string Sha64(string s) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    private static LipsyncEvent Ev(long t, long d, VisemeId v) => new(t, d, v, (int)v);

    private static IReadOnlyList<LipsyncEvent> SampleEvents() => new[]
    {
        Ev(  0, 100, VisemeId.V01),
        Ev(100, 120, VisemeId.V05),
        Ev(220, 150, VisemeId.V12),
        Ev(370, 80,  VisemeId.V20),
    };

    // ---- ungated pins ----

    [Fact] public void Schemas_Pinned()
    {
        MultilingualLipsyncSchedule.SchemaTag.Should().Be("cinema.lipsync.schedule.v1");
        PhonemeToVisemeMap         .SchemaTag.Should().Be("cinema.lipsync.phoneme.map.v1");
        MultilingualLipsyncSchedule.VisemeCount.Should().Be(40);
        PhonemeToVisemeMap.HashHexBytes.Should().Be(64);
    }

    [Fact] public void Namespaces_Pinned()
    {
        MultilingualLipsyncScheduleSigner.Ns.Should().Be("cinema.lipsync.schedule");
        PhonemeToVisemeMapSigner         .Ns.Should().Be("cinema.lipsync.phoneme.map");
        LipsyncAligner                   .Ns.Should().Be("cinema.lipsync.aligner");
    }

    [Fact] public void VisemeEnum_Has40_Contiguous()
    {
        var vals = Enum.GetValues<VisemeId>().Select(v => (int)v).OrderBy(x => x).ToArray();
        vals.Length.Should().Be(40);
        vals[0].Should().Be(1);
        vals[^1].Should().Be(40);
        for (int i = 1; i < vals.Length; i++) vals[i].Should().Be(vals[i - 1] + 1);
    }

    // ---- env-gated facts ----

    [Fact] public void Schedule_MintVerify_RoundTrip_TotalCorrect()
    {
        if (!Active) return;
        var s = MultilingualLipsyncScheduleSigner.Mint(5, Sha64("hello"), SampleEvents(), D, E, N);
        MultilingualLipsyncScheduleSigner.Verify(s, E, N).Should().BeTrue();
        s.TotalDurationMs.Should().Be(450); // 370+80
    }

    [Fact] public void Schedule_OverlappingEvents_Rejected()
    {
        if (!Active) return;
        var evs = new[]
        {
            Ev(0,   200, VisemeId.V01),
            Ev(100, 50,  VisemeId.V02), // overlaps prior
        };
        Action act = () => MultilingualLipsyncScheduleSigner.Mint(1, Sha64("t"), evs, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*event-overlap*");
    }

    [Fact] public void Schedule_DurationOutOfRange_Rejected()
    {
        if (!Active) return;
        var evs = new[] { Ev(0, 0, VisemeId.V01) };
        Action act = () => MultilingualLipsyncScheduleSigner.Mint(1, Sha64("t"), evs, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*event-dur-oor*");

        var evs2 = new[] { Ev(0, 5001, VisemeId.V01) };
        Action act2 = () => MultilingualLipsyncScheduleSigner.Mint(1, Sha64("t"), evs2, D, E, N);
        act2.Should().Throw<InvalidOperationException>().WithMessage("*event-dur-oor*");
    }

    [Fact] public void Schedule_NegativeBeat_Rejected()
    {
        if (!Active) return;
        Action act = () => MultilingualLipsyncScheduleSigner.Mint(-1, Sha64("t"), SampleEvents(), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*beat-negative*");
    }

    [Fact] public void Schedule_LanguageInvariant_SameCidForSameTextAndEvents()
    {
        if (!Active) return;
        // The schedule is language-invariant: identical (beat, text, events)
        // ⇒ identical ContentId ⇒ identical signature. Different "voice"
        // contexts can wrap this schedule for any nativity lane.
        var a = MultilingualLipsyncScheduleSigner.Mint(2, Sha64("krishna-line"), SampleEvents(), D, E, N);
        var b = MultilingualLipsyncScheduleSigner.Mint(2, Sha64("krishna-line"), SampleEvents(), D, E, N);
        a.ContentIdBlake2bHex.Should().Be(b.ContentIdBlake2bHex);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Schedule_TextDiff_ChangesCid()
    {
        if (!Active) return;
        var a = MultilingualLipsyncScheduleSigner.Mint(2, Sha64("line-a"), SampleEvents(), D, E, N);
        var b = MultilingualLipsyncScheduleSigner.Mint(2, Sha64("line-b"), SampleEvents(), D, E, N);
        a.ContentIdBlake2bHex.Should().NotBe(b.ContentIdBlake2bHex);
    }

    [Fact] public void Schedule_Forgery_TotalMs_Rejected()
    {
        if (!Active) return;
        var s = MultilingualLipsyncScheduleSigner.Mint(2, Sha64("t"), SampleEvents(), D, E, N);
        var bad = s with { TotalDurationMs = 9999 };
        MultilingualLipsyncScheduleSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Phoneme_Map_MintVerify_RoundTrip()
    {
        if (!Active) return;
        var voice = Sha64("voice-dna-krishna");
        var m = PhonemeToVisemeMapSigner.Mint(voice,
            new[] { "a", "i", "u", "m", "k" },
            new[] { VisemeId.V01, VisemeId.V02, VisemeId.V03, VisemeId.V20, VisemeId.V25 },
            D, E, N);
        PhonemeToVisemeMapSigner.Verify(m, E, N).Should().BeTrue();
    }

    [Fact] public void Phoneme_Map_DuplicatePhoneme_Rejected()
    {
        if (!Active) return;
        var voice = Sha64("voice");
        Action act = () => PhonemeToVisemeMapSigner.Mint(voice,
            new[] { "a", "a" }, new[] { VisemeId.V01, VisemeId.V02 }, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*phoneme-dup*");
    }

    [Fact] public void Phoneme_Map_CountMismatch_Rejected()
    {
        if (!Active) return;
        var voice = Sha64("voice");
        Action act = () => PhonemeToVisemeMapSigner.Mint(voice,
            new[] { "a", "b" }, new[] { VisemeId.V01 }, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*viseme-count-mismatch*");
    }

    [Fact] public void Aligner_ExactMatch_True()
    {
        if (!Active) return;
        var s = MultilingualLipsyncScheduleSigner.Mint(2, Sha64("t"), SampleEvents(), D, E, N);
        LipsyncAligner.AlignsWithin(s, s.Events, toleranceMs: 0).Should().BeTrue();
    }

    [Fact] public void Aligner_WithinTolerance_True_OutsideTolerance_False()
    {
        if (!Active) return;
        var s = MultilingualLipsyncScheduleSigner.Mint(2, Sha64("t"), SampleEvents(), D, E, N);
        // shift each by +5 ms
        var observed = s.Events.Select(e => new LipsyncEvent(e.StartTimeMs + 5, e.DurationMs, e.Viseme, e.VisemeOrdinal)).ToList();
        LipsyncAligner.AlignsWithin(s, observed, toleranceMs: 10).Should().BeTrue();
        LipsyncAligner.AlignsWithin(s, observed, toleranceMs: 4).Should().BeFalse();
    }

    [Fact] public void Aligner_WrongViseme_False_Regardless_OfTolerance()
    {
        if (!Active) return;
        var s = MultilingualLipsyncScheduleSigner.Mint(2, Sha64("t"), SampleEvents(), D, E, N);
        var observed = s.Events.ToList();
        var first = observed[0];
        observed[0] = new LipsyncEvent(first.StartTimeMs, first.DurationMs, VisemeId.V40, 40);
        LipsyncAligner.AlignsWithin(s, observed, toleranceMs: 5000).Should().BeFalse();
    }
}
