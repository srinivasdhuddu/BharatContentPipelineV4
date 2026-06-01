// Bharat Cinema OS · Tier 6.16 — Cinematic Comprehension Digest lock.
// Env: RUN_TIER6_16_CCL_COMPREHENSION_LOCK=1
// Ns: cinema.ccl.comprehension
// Closes TASK_CINEMATIC_COMPREHENSION_LAYER (aggregate "OS understands the film").

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ccl.V1.Comprehension;
using SharedLibrary.Intelligence.Ccl.V1.Verifier;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.NarrativeKernel.V1;
using Xunit;

namespace StackDiscipline.Tier616CclComprehensionLockGate;

public sealed class Tier616CclComprehensionLockGate
{
    private const string Ns = "cinema.ccl.comprehension";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_16_CCL_COMPREHENSION_LOCK") == "1";

    private const string CompRef = "film1-comp-2026-05-30";

    private static CclVerificationReport SignedReport(string compRef = CompRef, bool pass = true)
    {
        var report = CclVerificationReportSigner.Assemble(
            compositionRef: compRef,
            sampleCount: 4,
            axisCount:   3,
            verdictCount: 3,
            passCount:   pass ? 3 : 2,
            failCount:   pass ? 0 : 1,
            overallPass: pass,
            seed:        42,
            verdictsCsv: pass ? "axis-a:pass;axis-b:pass;axis-c:pass" : "axis-a:pass;axis-b:fail;axis-c:pass");
        return CclVerificationReportSigner.Sign(report, D, E, N);
    }

    private static List<BeatComprehension> SampleBeats() => new()
    {
        new BeatComprehension(1,  (int)StoryArchetype.Quest,     (int)EmotionFieldId.Vira,    (int)NativityLane.N01Telugu, 8),
        new BeatComprehension(2,  (int)StoryArchetype.Sacrifice, (int)EmotionFieldId.Karuna,  (int)NativityLane.N03Tamil, 17),
        new BeatComprehension(3,  (int)StoryArchetype.Sacrifice, (int)EmotionFieldId.Vira,    (int)NativityLane.N03Tamil, 18),
        new BeatComprehension(4,  (int)StoryArchetype.Reunion,   (int)EmotionFieldId.Shringara,(int)NativityLane.N03Tamil, 19),
    };

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Ns_Pinned() => CinematicComprehensionDigestSigner.Ns.Should().Be(Ns);
    [Fact] public void Schema_Pinned() =>
        CinematicComprehensionDigest.SchemaTag.Should().Be("cinema.ccl.comprehension.v1");
    [Fact] public void Beat_Schema_Pinned() =>
        BeatComprehension.SchemaTag.Should().Be("cinema.ccl.comprehension.beat.v1");
    [Fact] public void Felt_Fidelity_Bounds_Pinned()
    {
        CinematicComprehensionDigest.FidelityMin.Should().Be(0);
        CinematicComprehensionDigest.FidelityMax.Should().Be(10000);
    }

    // ── env-gated facts ──────────────────────────────────────────────
    [Fact] public void Mint_Round_Trip_Verifies()
    {
        if (!Active) return;
        var rep = SignedReport();
        var dig = CinematicComprehensionDigestSigner.Mint(CompRef, SampleBeats(), 8500, rep, D, E, N);
        CinematicComprehensionDigestSigner.Verify(dig, E, N).Should().BeTrue();
        dig.CompositionRef.Should().Be(CompRef);
        dig.BeatCount.Should().Be(4);
        dig.FeltFidelityBp.Should().Be(8500);
    }

    [Fact] public void Histograms_Sorted_Ascending_With_Correct_Counts()
    {
        if (!Active) return;
        var rep = SignedReport();
        var dig = CinematicComprehensionDigestSigner.Mint(CompRef, SampleBeats(), 9000, rep, D, E, N);

        // Archetype: Quest(1)=1, Sacrifice(6)=2, Reunion(8)=1 → sorted by ord asc
        dig.ArchetypeHistogram.Length.Should().Be(3);
        dig.ArchetypeHistogram[0].Should().Be(((int)StoryArchetype.Quest, 1));
        dig.ArchetypeHistogram[1].Should().Be(((int)StoryArchetype.Sacrifice, 2));
        dig.ArchetypeHistogram[2].Should().Be(((int)StoryArchetype.Reunion, 1));
        dig.DistinctArchetypeCount.Should().Be(3);

        // Lane: N01Telugu(1)=1, N03Tamil(3)=3
        dig.LaneHistogram.Length.Should().Be(2);
        dig.LaneHistogram[0].Cnt.Should().Be(1);
        dig.LaneHistogram[1].Cnt.Should().Be(3);
        dig.DistinctLaneCount.Should().Be(2);
    }

    [Fact] public void Determinism_Byte_Identical_Replay()
    {
        if (!Active) return;
        var rep = SignedReport();
        var a = CinematicComprehensionDigestSigner.Mint(CompRef, SampleBeats(), 7777, rep, D, E, N);
        var b = CinematicComprehensionDigestSigner.Mint(CompRef, SampleBeats(), 7777, rep, D, E, N);
        a.DigestHashBlake2b.Should().Be(b.DigestHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Tampered_Beats_Breaks_Verify()
    {
        if (!Active) return;
        var rep = SignedReport();
        var dig = CinematicComprehensionDigestSigner.Mint(CompRef, SampleBeats(), 8500, rep, D, E, N);
        // mutate one beat's rasa — histograms now disagree
        var muted = dig.Beats.SetItem(0, dig.Beats[0] with { DominantRasaOrdinal = (int)EmotionFieldId.Hasya });
        var forged = dig with { Beats = muted };
        CinematicComprehensionDigestSigner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Tampered_Felt_Fidelity_Breaks_Verify()
    {
        if (!Active) return;
        var rep = SignedReport();
        var dig = CinematicComprehensionDigestSigner.Mint(CompRef, SampleBeats(), 8500, rep, D, E, N);
        var forged = dig with { FeltFidelityBp = 9999 };
        CinematicComprehensionDigestSigner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Unverified_Report_FailClosed()
    {
        if (!Active) return;
        var rep = SignedReport();
        var tampered = rep with { BundleHashBlake2b = new string('A', 64) };
        Action act = () => CinematicComprehensionDigestSigner.Mint(CompRef, SampleBeats(), 8500, tampered, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*report-unverified*");
    }

    [Fact] public void Composition_Ref_Mismatch_FailClosed()
    {
        if (!Active) return;
        var rep = SignedReport(compRef: "different-film");
        Action act = () => CinematicComprehensionDigestSigner.Mint(CompRef, SampleBeats(), 8500, rep, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*report-composition-mismatch*");
    }

    [Fact] public void Empty_Beats_Refused()
    {
        if (!Active) return;
        var rep = SignedReport();
        Action act = () => CinematicComprehensionDigestSigner.Mint(CompRef, new List<BeatComprehension>(), 8500, rep, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*beats-empty*");
    }

    [Fact] public void Felt_Fidelity_OutOfRange_Refused()
    {
        if (!Active) return;
        var rep = SignedReport();
        Action act1 = () => CinematicComprehensionDigestSigner.Mint(CompRef, SampleBeats(), -1, rep, D, E, N);
        Action act2 = () => CinematicComprehensionDigestSigner.Mint(CompRef, SampleBeats(), 10001, rep, D, E, N);
        act1.Should().Throw<InvalidOperationException>().WithMessage("*felt-fidelity-oor*");
        act2.Should().Throw<InvalidOperationException>().WithMessage("*felt-fidelity-oor*");
    }

    [Fact] public void Beats_NotStrictAscending_Refused()
    {
        if (!Active) return;
        var rep = SignedReport();
        var bad = new List<BeatComprehension>
        {
            new(2, (int)StoryArchetype.Quest, (int)EmotionFieldId.Vira, (int)NativityLane.N01Telugu, 8),
            new(2, (int)StoryArchetype.Quest, (int)EmotionFieldId.Vira, (int)NativityLane.N01Telugu, 9),
        };
        Action act = () => CinematicComprehensionDigestSigner.Mint(CompRef, bad, 8500, rep, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*beats-not-strict-asc*");
    }

    [Fact] public void Undefined_Archetype_Refused()
    {
        if (!Active) return;
        var rep = SignedReport();
        var bad = new List<BeatComprehension>
        {
            new(1, 999, (int)EmotionFieldId.Vira, (int)NativityLane.N01Telugu, 8),
        };
        Action act = () => CinematicComprehensionDigestSigner.Mint(CompRef, bad, 8500, rep, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*archetype-undef*");
    }

    [Fact] public void Undefined_Rasa_Refused()
    {
        if (!Active) return;
        var rep = SignedReport();
        var bad = new List<BeatComprehension>
        {
            new(1, (int)StoryArchetype.Quest, 999, (int)NativityLane.N01Telugu, 8),
        };
        Action act = () => CinematicComprehensionDigestSigner.Mint(CompRef, bad, 8500, rep, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*rasa-undef*");
    }

    [Fact] public void Undefined_Lane_Refused()
    {
        if (!Active) return;
        var rep = SignedReport();
        var bad = new List<BeatComprehension>
        {
            new(1, (int)StoryArchetype.Quest, (int)EmotionFieldId.Vira, 999, 8),
        };
        Action act = () => CinematicComprehensionDigestSigner.Mint(CompRef, bad, 8500, rep, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*lane-undef*");
    }

    [Fact] public void Tod_OutOfRange_Refused()
    {
        if (!Active) return;
        var rep = SignedReport();
        var bad = new List<BeatComprehension>
        {
            new(1, (int)StoryArchetype.Quest, (int)EmotionFieldId.Vira, (int)NativityLane.N01Telugu, 24),
        };
        Action act = () => CinematicComprehensionDigestSigner.Mint(CompRef, bad, 8500, rep, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*tod-ordinal-oor*");
    }

    [Fact] public void Empty_Composition_Ref_Refused()
    {
        if (!Active) return;
        var rep = SignedReport(compRef: "x");
        Action act = () => CinematicComprehensionDigestSigner.Mint(" ", SampleBeats(), 8500, rep, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*composition-ref-empty*");
    }

    [Fact] public void Report_Pass_Counts_Bound_To_Digest()
    {
        if (!Active) return;
        var rep = SignedReport(pass: false);
        var dig = CinematicComprehensionDigestSigner.Mint(CompRef, SampleBeats(), 6000, rep, D, E, N);
        dig.PassCount.Should().Be(2);
        dig.FailCount.Should().Be(1);
        dig.ReportOverallPass.Should().BeFalse();
        dig.ReportBundleHashBlake2b.Should().Be(rep.BundleHashBlake2b);
    }

    [Fact] public void Tampered_PassCount_Breaks_Verify()
    {
        if (!Active) return;
        var rep = SignedReport();
        var dig = CinematicComprehensionDigestSigner.Mint(CompRef, SampleBeats(), 8500, rep, D, E, N);
        var forged = dig with { PassCount = 99 };
        CinematicComprehensionDigestSigner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Different_Composition_Different_Digest()
    {
        if (!Active) return;
        var r1 = SignedReport(compRef: "film-A");
        var r2 = SignedReport(compRef: "film-B");
        var d1 = CinematicComprehensionDigestSigner.Mint("film-A", SampleBeats(), 8500, r1, D, E, N);
        var d2 = CinematicComprehensionDigestSigner.Mint("film-B", SampleBeats(), 8500, r2, D, E, N);
        d1.DigestHashBlake2b.Should().NotBe(d2.DigestHashBlake2b);
    }
}
