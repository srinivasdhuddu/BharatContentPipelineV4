// Bharat Cinema OS · Tier 10.6 · Caption Directive lock gate.
// Env: RUN_TIER10_6_CAPTION_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Acpbr.V1;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using Xunit;

namespace StackDiscipline.Tier106CaptionLockGate;

public sealed class Tier106CaptionLockGate
{
    private const string Ns = "cinema.acpbr.caption";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER10_6_CAPTION_LOCK") == "1";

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

    private static IReadOnlyDictionary<NativityLane, IReadOnlyList<string>> Lanes(long beats, params NativityLane[] which) =>
        which.ToDictionary(l => l, l => (IReadOnlyList<string>)Enumerable.Range(0, (int)beats)
            .Select(i => $"[{l.Tag()}] beat {i}").ToList());

    // ── ungated ───────────────────────────────────────────────────────
    [Fact] public void Schema_Pinned() => AcpbrCaptionDirectivePacket.SchemaTag.Should().Be("cinema.acpbr.caption.v1");
    [Fact] public void Namespace_Pinned() => AcpbrCaptionDirectiveComposer.Ns.Should().Be(Ns);
    [Fact] public void Reason_Format() => AcpbrCaptionDirectiveComposer.Reason("x").Should().Be(Ns + "/x");
    [Fact] public void Position_Vocab_Locked() =>
        AcpbrCaptionDirectivePacket.ValidPositions.Should().BeEquivalentTo(new[]{"lower-third","center","upper-third"});
    [Fact] public void Style_Vocab_Locked() =>
        AcpbrCaptionDirectivePacket.ValidStyles.Should().BeEquivalentTo(new[]{"narrative","epiphanic","war-cry"});

    // ── env-gated ─────────────────────────────────────────────────────
    [Fact] public void Compose_Verify_RoundTrip()
    {
        if (!Active) return;
        var p = Pipeline("film-cap-rt");
        var lanes = Lanes(p.Render.BeatCount, NativityLane.N01Telugu, NativityLane.N02Hindi, NativityLane.N13Sanskrit);
        var cap = AcpbrCaptionDirectiveComposer.Compose(p.Render, lanes, D, E, N);
        AcpbrCaptionDirectiveComposer.Verify(cap, E, N).Should().BeTrue();
        cap.BeatCount.Should().Be(p.Render.BeatCount);
        cap.Directives.Should().HaveCount((int)p.Render.BeatCount);
        cap.LaneTracks.Should().HaveCount(3);
        cap.LaneCoverage.Should().BeInAscendingOrder(StringComparer.Ordinal);
    }

    [Fact] public void Weights_SnapTo_Hundreds_And_InRange()
    {
        if (!Active) return;
        var p = Pipeline("film-cap-weights");
        var cap = AcpbrCaptionDirectiveComposer.Compose(p.Render, Lanes(p.Render.BeatCount, NativityLane.N01Telugu), D, E, N);
        cap.Directives.All(d => d.TypographyWeight % 100 == 0).Should().BeTrue();
        cap.Directives.All(d => d.TypographyWeight is >= 300 and <= 900).Should().BeTrue();
    }

    [Fact] public void Divine_Beats_Epiphanic_Centered_Heavy()
    {
        if (!Active) return;
        // very high divinity/awe → bloom strong → center+epiphanic+heavy weight
        var p = Pipeline("film-cap-divine", b => MakeEns(b, 0.05, 0.95, 0.05, 0.95, 0.95, 0.05, 0.95, 0.05));
        var cap = AcpbrCaptionDirectiveComposer.Compose(p.Render, Lanes(p.Render.BeatCount, NativityLane.N13Sanskrit), D, E, N);
        cap.Directives.Any(d => d.Position == "center" && d.Style == "epiphanic" && d.TypographyWeight >= 700)
            .Should().BeTrue();
    }

    [Fact] public void Chaos_Beats_WarCry_Style()
    {
        if (!Active) return;
        var p = Pipeline("film-cap-chaos", b => MakeEns(b, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.95));
        var cap = AcpbrCaptionDirectiveComposer.Compose(p.Render, Lanes(p.Render.BeatCount, NativityLane.N02Hindi), D, E, N);
        cap.Directives.Any(d => d.Style == "war-cry").Should().BeTrue();
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var p = Pipeline("film-cap-det");
        var lanes = Lanes(p.Render.BeatCount, NativityLane.N01Telugu, NativityLane.N02Hindi);
        var a = AcpbrCaptionDirectiveComposer.Compose(p.Render, lanes, D, E, N);
        var b = AcpbrCaptionDirectiveComposer.Compose(p.Render, lanes, D, E, N);
        b.PacketHashBlake2bHex.Should().Be(a.PacketHashBlake2bHex);
        b.SignatureHex.Should().Be(a.SignatureHex);
    }

    [Fact] public void Refuses_Null_Render()
    {
        if (!Active) return;
        ((Action)(() => AcpbrCaptionDirectiveComposer.Compose(null!, Lanes(2, NativityLane.N01Telugu), D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*render-null*");
    }

    [Fact] public void Refuses_Empty_Lanes()
    {
        if (!Active) return;
        var p = Pipeline("film-cap-empty");
        ((Action)(() => AcpbrCaptionDirectiveComposer.Compose(p.Render,
            new Dictionary<NativityLane, IReadOnlyList<string>>(), D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*lanes-empty*");
    }

    [Fact] public void Refuses_Lane_BeatCount_Mismatch()
    {
        if (!Active) return;
        var p = Pipeline("film-cap-mis");
        var bad = new Dictionary<NativityLane, IReadOnlyList<string>>
        {
            [NativityLane.N01Telugu] = new[] { "only-one-line" },
        };
        ((Action)(() => AcpbrCaptionDirectiveComposer.Compose(p.Render, bad, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*lane-beat-mismatch*N01*");
    }

    [Fact] public void Refuses_Null_Line_Element()
    {
        if (!Active) return;
        var p = Pipeline("film-cap-nul");
        var lines = new string[p.Render.BeatCount];
        for (int i = 0; i < lines.Length; i++) lines[i] = $"x{i}";
        lines[0] = null!;
        var bad = new Dictionary<NativityLane, IReadOnlyList<string>>
        {
            [NativityLane.N01Telugu] = lines,
        };
        ((Action)(() => AcpbrCaptionDirectiveComposer.Compose(p.Render, bad, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*line-null*");
    }

    [Fact] public void Verify_Rejects_Tampered_Line()
    {
        if (!Active) return;
        var p = Pipeline("film-cap-tamper");
        var lanes = Lanes(p.Render.BeatCount, NativityLane.N01Telugu);
        var cap   = AcpbrCaptionDirectiveComposer.Compose(p.Render, lanes, D, E, N);
        var t0    = cap.LaneTracks[0];
        var newLines = t0.Lines.ToArray();
        newLines[0] = "ATTACKER-INJECTED";
        var tampered = cap with
        {
            LaneTracks = new[] { t0 with { Lines = newLines } },
        };
        AcpbrCaptionDirectiveComposer.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact] public void Verify_Rejects_Tampered_Weight()
    {
        if (!Active) return;
        var p = Pipeline("film-cap-tw");
        var cap = AcpbrCaptionDirectiveComposer.Compose(p.Render, Lanes(p.Render.BeatCount, NativityLane.N01Telugu), D, E, N);
        var d0  = cap.Directives[0] with { TypographyWeight = 350 }; // not snapped to 100
        var bad = cap with { Directives = cap.Directives.Select((d, i) => i == 0 ? d0 : d).ToList() };
        AcpbrCaptionDirectiveComposer.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Verify_Rejects_Unsorted_Coverage()
    {
        if (!Active) return;
        var p = Pipeline("film-cap-sort");
        var cap = AcpbrCaptionDirectiveComposer.Compose(p.Render,
            Lanes(p.Render.BeatCount, NativityLane.N01Telugu, NativityLane.N02Hindi), D, E, N);
        var bad = cap with { LaneCoverage = new[] { "N02", "N01" } };
        AcpbrCaptionDirectiveComposer.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Verify_Rejects_BadPosition()
    {
        if (!Active) return;
        var p = Pipeline("film-cap-pos");
        var cap = AcpbrCaptionDirectiveComposer.Compose(p.Render, Lanes(p.Render.BeatCount, NativityLane.N01Telugu), D, E, N);
        var d0 = cap.Directives[0] with { Position = "skywriting" };
        var bad = cap with { Directives = cap.Directives.Select((d, i) => i == 0 ? d0 : d).ToList() };
        AcpbrCaptionDirectiveComposer.Verify(bad, E, N).Should().BeFalse();
    }
}
