// E13.T5 — Beat timeline (KAN-260).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Thermo.V1.Beat;
using SharedLibrary.Intelligence.Thermo.V1.Field;
using SharedLibrary.Intelligence.Thermo.V1.Flux;
using SharedLibrary.Intelligence.Thermo.V1.Timeline;
using Xunit;

namespace IntegrationTests.Thermo;

[Trait("Phase", "Real-Thermo-T5")]
public sealed class BeatTimelineTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static PressureFieldSnapshot Snap(string runId = "r-01", int step = 0)
    {
        var cells = ImmutableArray.Create(
            new PressureCell("a", 2_000_000L, "shanta", 1_000_000L),
            new PressureCell("b",   500_000L, "veera",  1_000_000L),
            new PressureCell("c", 1_000_000L, "karuna", 1_000_000L));
        return PressureFieldSnapshotSigner.Sign(
            PressureFieldSnapshotSigner.Assemble(runId, step, cells), D, E, N);
    }

    private static ImmutableArray<PressureEdge> Edges() => ImmutableArray.Create(
        new PressureEdge("a", "b", 500_000L),
        new PressureEdge("b", "c", 250_000L));

    private static ImmutableArray<EmergentBeat> Beats(string runId = "r-01", int step = 0)
    {
        var s = Snap(runId, step);
        var f = PressureFluxComputer.Compute(s, Edges(), D, E, N);
        return BeatExtractor.Extract(s, f, 100_000L, runId, step, D, E, N);
    }

    [Fact]
    public void Assemble_Sign_Verify_Roundtrip()
    {
        var beats = Beats();
        var r = BeatTimelineSigner.Sign(
            BeatTimelineSigner.Assemble("r-01", 0, 0, beats, E, N), D, E, N);
        BeatTimelineSigner.Verify(r, E, N).Should().BeTrue();
        r.BeatCount.Should().Be(beats.Length);
        r.Schema.Should().Be(BeatTimelineReceipt.SchemaTag);
    }

    [Fact]
    public void Empty_Window_Is_Allowed()
    {
        var r = BeatTimelineSigner.Sign(
            BeatTimelineSigner.Assemble("r-01", 0, 3, ImmutableArray<EmergentBeat>.Empty, E, N), D, E, N);
        BeatTimelineSigner.Verify(r, E, N).Should().BeTrue();
        r.BeatCount.Should().Be(0);
    }

    [Fact]
    public void Merkle_Hash_Differs_When_A_Beat_Differs()
    {
        var bA = Beats("r-01", 0);
        var bB = Beats("r-01", 1); // step changes → different beat hash
        // ensure both windows accept their own beats
        var rA = BeatTimelineSigner.Assemble("r-01", 0, 1, bA, E, N);
        var rB = BeatTimelineSigner.Assemble("r-01", 0, 1, bB, E, N);
        rA.BeatsMerkleHashBlake2b.Should().NotBe(rB.BeatsMerkleHashBlake2b);
    }

    [Fact]
    public void Refuses_Run_Id_Empty()
    {
        Action act = () => BeatTimelineSigner.Assemble("", 0, 0, Beats(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.timeline|run-id-empty");
    }

    [Fact]
    public void Refuses_From_Step_Negative()
    {
        Action act = () => BeatTimelineSigner.Assemble("r-01", -1, 0, ImmutableArray<EmergentBeat>.Empty, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.timeline|from-step-negative");
    }

    [Fact]
    public void Refuses_Step_From_Greater_Than_To()
    {
        Action act = () => BeatTimelineSigner.Assemble("r-01", 5, 2, ImmutableArray<EmergentBeat>.Empty, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.timeline|step-from-greater-than-to");
    }

    [Fact]
    public void Refuses_Beats_Default()
    {
        Action act = () => BeatTimelineSigner.Assemble("r-01", 0, 0, default, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.timeline|beats-default");
    }

    [Fact]
    public void Refuses_Beat_Unsigned()
    {
        var beats = Beats();
        var bad = beats.SetItem(0, beats[0] with { SignatureHex = "" });
        Action act = () => BeatTimelineSigner.Assemble("r-01", 0, 0, bad, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.timeline|beat-unsigned");
    }

    [Fact]
    public void Refuses_Beat_RunId_Mismatch()
    {
        var beats = Beats("r-other");
        Action act = () => BeatTimelineSigner.Assemble("r-01", 0, 0, beats, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.timeline|beat-runid-mismatch");
    }

    [Fact]
    public void Refuses_Beat_Step_Out_Of_Range()
    {
        var beats = Beats("r-01", 5);
        Action act = () => BeatTimelineSigner.Assemble("r-01", 0, 2, beats, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.timeline|beat-step-out-of-range");
    }

    [Fact]
    public void Tamper_Beat_Count_Breaks_Verify()
    {
        var r = BeatTimelineSigner.Sign(
            BeatTimelineSigner.Assemble("r-01", 0, 0, Beats(), E, N), D, E, N);
        BeatTimelineSigner.Verify(r with { BeatCount = 999 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Empty_Merkle_Is_Deterministic_Across_Calls()
    {
        var h1 = BeatTimelineSigner.ComputeMerkleHex(ImmutableArray<EmergentBeat>.Empty);
        var h2 = BeatTimelineSigner.ComputeMerkleHex(ImmutableArray<EmergentBeat>.Empty);
        h1.Should().Be(h2);
    }
}
