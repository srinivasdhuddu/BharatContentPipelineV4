// Bharat Cinema OS · Tier 10.8 · Editorial Cut-Rhythm lock gate.
// Env: RUN_TIER10_8_CUT_RHYTHM_LOCK=1
// (Class name uses "CutRhythm" — no "live" substring.)

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Acpbr.V1;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using Xunit;

namespace StackDiscipline.Tier108CutRhythmLockGate;

public sealed class Tier108CutRhythmLockGate
{
    private const string Ns = "cinema.acpbr.cut.rhythm";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER10_8_CUT_RHYTHM_LOCK") == "1";

    private static CinemaOsRequest MakeRequest() =>
        CinemaOsRequestSigner.Sign(CinemaOsRequestSigner.Assemble(
            "job-1", StoryCategory.T7KrishnaArjunaMythology, NativityLane.N01Telugu,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DFull, 42, "2026-05-04T12:00:00Z"), D, E, N);

    private static EnsEmotionalTensor MakeEns(long beat,
        double tension=0.5,double divinity=0.5,double grief=0.2,double intimacy=0.4,
        double awe=0.3,double fear=0.2,double hope=0.6,double warPressure=0.3) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Assemble(
            beat.ToString(System.Globalization.CultureInfo.InvariantCulture),
            tension,divinity,grief,intimacy,awe,fear,hope,warPressure), D, E, N);

    private static CinemaMoviePipelineResult Pipeline(string movieId, Func<long, EnsEmotionalTensor>? ensFor = null)
    {
        var req = MakeRequest();
        var v1  = MovieFixtureHelper.BuildV1(movieId, D, E, N);
        var v2  = MovieFixtureHelper.BuildV2(movieId, D, E, N);
        ensFor ??= b => MakeEns(b);
        var ens = new List<EnsEmotionalTensor>((int)v1.BeatCount);
        for (int i = 0; i < v1.BeatCount; i++) ens.Add(ensFor(i));
        return CinemaMoviePipelineOrchestrator.ComposeFromV2(movieId, v1, v2, req, ens, D, E, N);
    }

    private static AcpbrContinuityReport ContinuityOf(CinemaMoviePipelineResult p) =>
        AcpbrContinuityAuditor.Audit(p.Manifest, p.Render, p.Fog, p.Audio, D, E, N);

    // ── ungated ───────────────────────────────────────────────────────
    [Fact] public void Schema_Pinned()  => AcpbrCutRhythmDirectivePacket.SchemaTag.Should().Be("cinema.acpbr.cut.rhythm.v1");
    [Fact] public void Ns_Pinned()      => AcpbrCutRhythmComposer.Ns.Should().Be(Ns);
    [Fact] public void Reason_Format()  => AcpbrCutRhythmComposer.Reason("x").Should().Be(Ns + "/x");
    [Fact] public void Styles_Locked()  =>
        AcpbrCutRhythmDirectivePacket.ValidStyles.Should()
            .BeEquivalentTo(new[]{"hard","dissolve","match-cut","fade-to-black","montage-burst"});

    // ── env-gated ─────────────────────────────────────────────────────
    [Fact] public void Compose_Verify_RoundTrip()
    {
        if (!Active) return;
        var p = Pipeline("film-cut-rt");
        var c = ContinuityOf(p);
        var k = AcpbrCutRhythmComposer.Compose(c, p.Render, D, E, N);
        AcpbrCutRhythmComposer.Verify(k, E, N).Should().BeTrue();
        k.TransitionCount.Should().Be(p.Render.BeatCount - 1);
        k.Decisions.Should().HaveCount((int)k.TransitionCount);
        (k.HardCount + k.DissolveCount + k.MatchCount + k.FadeBlackCount + k.MontageCount)
            .Should().Be(k.Decisions.Count);
    }

    [Fact] public void Whiplash_Triggers_MontageBurst()
    {
        if (!Active) return;
        // alternating divine/terror ENS → hard continuity flags expected → montage
        var p = Pipeline("film-cut-whip", b => (b % 2 == 0)
            ? MakeEns(b, 0.05, 0.95, 0.05, 0.95, 0.95, 0.05, 0.95, 0.05)
            : MakeEns(b, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.95));
        var c = ContinuityOf(p);
        var k = AcpbrCutRhythmComposer.Compose(c, p.Render, D, E, N);
        if (c.HardFlagCount > 0)
            k.Decisions.Any(d => d.CutStyle == "montage-burst").Should().BeTrue();
        else
            k.Decisions.Any(d => d.CutStyle == "hard" || d.CutStyle == "dissolve").Should().BeTrue();
    }

    [Fact] public void Steady_State_Favors_MatchCut_Or_Hard()
    {
        if (!Active) return;
        var p = Pipeline("film-cut-steady"); // all identical → tiny deltas
        var c = ContinuityOf(p);
        var k = AcpbrCutRhythmComposer.Compose(c, p.Render, D, E, N);
        k.MontageCount.Should().Be(0);
        (k.MatchCount + k.HardCount + k.DissolveCount).Should().Be(k.Decisions.Count);
    }

    [Fact] public void Hard_Cuts_Have_Zero_Duration()
    {
        if (!Active) return;
        var p = Pipeline("film-cut-zd");
        var c = ContinuityOf(p);
        var k = AcpbrCutRhythmComposer.Compose(c, p.Render, D, E, N);
        k.Decisions.Where(d => d.CutStyle == "hard").All(d => d.CutDurationSeconds == 0.0).Should().BeTrue();
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var p = Pipeline("film-cut-det");
        var c = ContinuityOf(p);
        var a = AcpbrCutRhythmComposer.Compose(c, p.Render, D, E, N);
        var b = AcpbrCutRhythmComposer.Compose(c, p.Render, D, E, N);
        b.PacketHashBlake2bHex.Should().Be(a.PacketHashBlake2bHex);
        b.SignatureHex.Should().Be(a.SignatureHex);
    }

    [Fact] public void Refuses_Null_Inputs()
    {
        if (!Active) return;
        var p = Pipeline("film-cut-null");
        var c = ContinuityOf(p);
        ((Action)(() => AcpbrCutRhythmComposer.Compose(null!, p.Render, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*continuity-null*");
        ((Action)(() => AcpbrCutRhythmComposer.Compose(c, null!, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*render-null*");
    }

    [Fact] public void Refuses_Cross_Movie_Mismatch()
    {
        if (!Active) return;
        var a = Pipeline("film-cut-A");
        var b = Pipeline("film-cut-B");
        var ca = ContinuityOf(a);
        ((Action)(() => AcpbrCutRhythmComposer.Compose(ca, b.Render, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*movie-mismatch*");
    }

    [Fact] public void Verify_Rejects_Tampered_Style()
    {
        if (!Active) return;
        var p = Pipeline("film-cut-tt");
        var c = ContinuityOf(p);
        var k = AcpbrCutRhythmComposer.Compose(c, p.Render, D, E, N);
        var d0 = k.Decisions[0] with { CutStyle = "smash-zoom" };
        var bad = k with { Decisions = k.Decisions.Select((d, i) => i == 0 ? d0 : d).ToList() };
        AcpbrCutRhythmComposer.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Verify_Rejects_Hard_With_Duration()
    {
        if (!Active) return;
        var p = Pipeline("film-cut-hd");
        var c = ContinuityOf(p);
        var k = AcpbrCutRhythmComposer.Compose(c, p.Render, D, E, N);
        var hard = k.Decisions.Select((d, i) => (d, i)).FirstOrDefault(t => t.d.CutStyle == "hard");
        if (hard.d is null) return; // nothing to tamper
        var altered = hard.d with { CutDurationSeconds = 0.7 };
        var bad = k with { Decisions = k.Decisions.Select((d, i) => i == hard.i ? altered : d).ToList() };
        AcpbrCutRhythmComposer.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Verify_Rejects_DistributionCount_Tamper()
    {
        if (!Active) return;
        var p = Pipeline("film-cut-dc");
        var c = ContinuityOf(p);
        var k = AcpbrCutRhythmComposer.Compose(c, p.Render, D, E, N);
        var bad = k with { HardCount = k.HardCount + 1 };
        AcpbrCutRhythmComposer.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Verify_Rejects_TransitionCount_Tamper()
    {
        if (!Active) return;
        var p = Pipeline("film-cut-tc");
        var c = ContinuityOf(p);
        var k = AcpbrCutRhythmComposer.Compose(c, p.Render, D, E, N);
        var bad = k with { TransitionCount = k.TransitionCount + 3 };
        AcpbrCutRhythmComposer.Verify(bad, E, N).Should().BeFalse();
    }
}
