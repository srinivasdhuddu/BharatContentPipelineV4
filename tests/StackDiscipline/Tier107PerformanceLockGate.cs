// Bharat Cinema OS · Tier 10.7 · Performance / Voice Directive lock gate.
// Env: RUN_TIER10_7_PERFORMANCE_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Acpbr.V1;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using Xunit;

namespace StackDiscipline.Tier107PerformanceLockGate;

public sealed class Tier107PerformanceLockGate
{
    private const string Ns = "cinema.acpbr.performance";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER10_7_PERFORMANCE_LOCK") == "1";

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

    // ── ungated ───────────────────────────────────────────────────────
    [Fact] public void Schema_Pinned()    => AcpbrPerformanceDirectivePacket.SchemaTag.Should().Be("cinema.acpbr.performance.v1");
    [Fact] public void Namespace_Pinned() => AcpbrPerformanceDirectiveComposer.Ns.Should().Be(Ns);
    [Fact] public void Reason_Format()    => AcpbrPerformanceDirectiveComposer.Reason("x").Should().Be(Ns + "/x");
    [Fact] public void Range_Pins()
    {
        AcpbrPerformanceDirectivePacket.BreathLo.Should().Be(0.1);
        AcpbrPerformanceDirectivePacket.BreathHi.Should().Be(1.5);
        AcpbrPerformanceDirectivePacket.PitchCentsHi.Should().Be(600.0);
        AcpbrPerformanceDirectivePacket.VolumeLo.Should().Be(-12.0);
    }

    // ── env-gated ─────────────────────────────────────────────────────
    [Fact] public void Compose_Verify_RoundTrip()
    {
        if (!Active) return;
        var p = Pipeline("film-perf-rt");
        var roles = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["arjuna"] = 1.0, ["krishna_avatar"] = 0.85, ["sanjaya"] = 0.4,
        };
        var perf = AcpbrPerformanceDirectiveComposer.Compose(p.Render, roles, D, E, N);
        AcpbrPerformanceDirectiveComposer.Verify(perf, E, N).Should().BeTrue();
        perf.RoleTracks.Should().HaveCount(3);
        perf.RoleCoverage.Should().BeInAscendingOrder(StringComparer.Ordinal);
        perf.RoleTracks.All(t => t.PerBeat.Count == p.Render.BeatCount).Should().BeTrue();
    }

    [Fact] public void Reactivity_Zero_Stays_At_Baseline()
    {
        if (!Active) return;
        var p = Pipeline("film-perf-zero", b => MakeEns(b, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.95));
        var roles = new Dictionary<string, double> { ["bystander"] = 0.0 };
        var perf  = AcpbrPerformanceDirectiveComposer.Compose(p.Render, roles, D, E, N);
        var t = perf.RoleTracks[0];
        t.PerBeat.All(x => Math.Abs(x.BreathRateHz - 0.25)         < 1e-9).Should().BeTrue();
        t.PerBeat.All(x => Math.Abs(x.SpeechPaceMultiplier - 1.0)  < 1e-9).Should().BeTrue();
        t.PerBeat.All(x => Math.Abs(x.PitchCentsShift - 0.0)       < 1e-9).Should().BeTrue();
        t.PerBeat.All(x => Math.Abs(x.GazeFocusFactor - 0.3)       < 1e-9).Should().BeTrue();
    }

    [Fact] public void High_Reactivity_Hot_Beat_Heightens_Breath_And_Body()
    {
        if (!Active) return;
        var p = Pipeline("film-perf-hot", b => MakeEns(b, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.95));
        var roles = new Dictionary<string, double> { ["arjuna"] = 1.0 };
        var perf  = AcpbrPerformanceDirectiveComposer.Compose(p.Render, roles, D, E, N);
        var t = perf.RoleTracks[0];
        t.PerBeat.Any(x => x.BreathRateHz       > 0.7).Should().BeTrue();
        t.PerBeat.Any(x => x.BodyTensionFactor  > 0.5).Should().BeTrue();
        t.PerBeat.Any(x => x.VolumeDb           > 0.0).Should().BeTrue();
    }

    [Fact] public void Divine_Beat_Lifts_Pitch_And_Range()
    {
        if (!Active) return;
        var p = Pipeline("film-perf-div", b => MakeEns(b, 0.05, 0.95, 0.05, 0.95, 0.95, 0.05, 0.95, 0.05));
        var roles = new Dictionary<string, double> { ["krishna_avatar"] = 1.0 };
        var perf  = AcpbrPerformanceDirectiveComposer.Compose(p.Render, roles, D, E, N);
        var t = perf.RoleTracks[0];
        t.PerBeat.Any(x => x.PitchCentsShift     > 100.0).Should().BeTrue();
        t.PerBeat.Any(x => x.PitchRangeSemitones > 10.0).Should().BeTrue();
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var p = Pipeline("film-perf-det");
        var roles = new Dictionary<string, double> { ["arjuna"] = 0.9, ["krishna_avatar"] = 0.8 };
        var a = AcpbrPerformanceDirectiveComposer.Compose(p.Render, roles, D, E, N);
        var b = AcpbrPerformanceDirectiveComposer.Compose(p.Render, roles, D, E, N);
        b.PacketHashBlake2bHex.Should().Be(a.PacketHashBlake2bHex);
        b.SignatureHex.Should().Be(a.SignatureHex);
    }

    [Fact] public void Refuses_Null_Render()
    {
        if (!Active) return;
        ((Action)(() => AcpbrPerformanceDirectiveComposer.Compose(null!,
            new Dictionary<string, double>{["x"]=1.0}, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*render-null*");
    }

    [Fact] public void Refuses_Empty_Roles()
    {
        if (!Active) return;
        var p = Pipeline("film-perf-er");
        ((Action)(() => AcpbrPerformanceDirectiveComposer.Compose(p.Render,
            new Dictionary<string, double>(), D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*roles-empty*");
    }

    [Fact] public void Refuses_Blank_Role_Id()
    {
        if (!Active) return;
        var p = Pipeline("film-perf-blank");
        ((Action)(() => AcpbrPerformanceDirectiveComposer.Compose(p.Render,
            new Dictionary<string, double>{["  "]=0.5}, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*role-id-blank*");
    }

    [Fact] public void Refuses_Reactivity_OutOfRange()
    {
        if (!Active) return;
        var p = Pipeline("film-perf-oob");
        ((Action)(() => AcpbrPerformanceDirectiveComposer.Compose(p.Render,
            new Dictionary<string, double>{["arjuna"]=1.5}, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*reactivity-out-of-range*arjuna*");
    }

    [Fact] public void Verify_Rejects_Tampered_Volume()
    {
        if (!Active) return;
        var p = Pipeline("film-perf-tv");
        var perf = AcpbrPerformanceDirectiveComposer.Compose(p.Render,
            new Dictionary<string, double>{["arjuna"]=1.0}, D, E, N);
        var t0   = perf.RoleTracks[0];
        var beats = t0.PerBeat.ToArray();
        beats[0] = beats[0] with { VolumeDb = 99.0 }; // out of range
        var bad = perf with
        {
            RoleTracks = new[] { t0 with { PerBeat = beats } },
        };
        AcpbrPerformanceDirectiveComposer.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Verify_Rejects_Unsorted_Coverage()
    {
        if (!Active) return;
        var p = Pipeline("film-perf-sort");
        var perf = AcpbrPerformanceDirectiveComposer.Compose(p.Render,
            new Dictionary<string, double>{["arjuna"]=1.0, ["krishna_avatar"]=0.9}, D, E, N);
        var bad = perf with { RoleCoverage = perf.RoleCoverage.Reverse().ToList() };
        AcpbrPerformanceDirectiveComposer.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Verify_Rejects_Role_Id_Swap()
    {
        if (!Active) return;
        var p = Pipeline("film-perf-rid");
        var perf = AcpbrPerformanceDirectiveComposer.Compose(p.Render,
            new Dictionary<string, double>{["arjuna"]=1.0, ["krishna_avatar"]=0.9}, D, E, N);
        var t0   = perf.RoleTracks[0];
        var bad  = perf with
        {
            RoleTracks = new[] { t0 with { RoleId = "attacker" }, perf.RoleTracks[1] },
        };
        AcpbrPerformanceDirectiveComposer.Verify(bad, E, N).Should().BeFalse();
    }
}
