// E43 — Narrative Energy Simulation (NES).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Nes.V1;
using Xunit;

namespace IntegrationTests.Nes;

[Trait("Phase", "Real-Nes-E43")]
public sealed class NesEnergyTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static EnsEmotionalTensor Tensor(string beat = "b1", long seed = 42) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Sample(beat, seed), D, E, N);

    private static EnsEmotionalTensor TensorWith(string beat, double tension, double divinity, double grief,
        double intimacy, double awe, double fear, double hope, double war) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beat, tension, divinity, grief, intimacy, awe, fear, hope, war),
            D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var r = NesEnergySigner.Sign(NesEnergySigner.Assemble(Tensor(), "s", "n", 0.0, 0.0, 0.0), D, E, N);
        NesEnergySigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(NesEnergyReceipt.SchemaTag);
    }

    [Fact]
    public void Determinism()
    {
        var a = NesEnergySigner.Sign(NesEnergySigner.Assemble(Tensor(), "s", "n", 0.1, 0.2, 0.3), D, E, N);
        var b = NesEnergySigner.Sign(NesEnergySigner.Assemble(Tensor(), "s", "n", 0.1, 0.2, 0.3), D, E, N);
        a.EnergyHashBlake2b.Should().Be(b.EnergyHashBlake2b);
    }

    [Fact]
    public void Posteriors_Are_Prior_Plus_Increment_Clamped()
    {
        var r = NesEnergySigner.Assemble(Tensor(), "s", "n", 0.1, 0.2, 0.3);
        r.TensionPosterior.Should().BeApproximately(Math.Min(1.0, 0.1 + r.TensionIncrement), 1e-12);
        r.MythologyPosterior.Should().BeApproximately(Math.Min(1.0, 0.2 + r.MythologyIncrement), 1e-12);
        r.SymbolicGravityPosterior.Should().BeApproximately(Math.Min(1.0, 0.3 + r.SymbolicGravityIncrement), 1e-12);
    }

    [Fact]
    public void Increments_Bounded_By_Scale()
    {
        var r = NesEnergySigner.Assemble(Tensor(), "s", "n", 0.0, 0.0, 0.0);
        r.TensionIncrement.Should().BeInRange(0.0, NesEnergyReceipt.IncrementScale);
        r.MythologyIncrement.Should().BeInRange(0.0, NesEnergyReceipt.IncrementScale);
        r.SymbolicGravityIncrement.Should().BeInRange(0.0, NesEnergyReceipt.IncrementScale);
    }

    [Fact]
    public void Tension_Threshold_Crossing_Triggers_Emergence()
    {
        // Max-tension tensor → ΔT = 0.1; prior 0.70 → posterior 0.80 ≥ 0.75
        var t = TensorWith("b-cross", tension: 1.0, divinity: 0.0, grief: 0.0,
            intimacy: 0.0, awe: 0.0, fear: 1.0, hope: 0.0, war: 1.0);
        var r = NesEnergySigner.Assemble(t, "s", "n", 0.70, 0.0, 0.0);
        r.TensionThresholdCrossed.Should().BeTrue();
        r.EmergentSceneTriggered.Should().BeTrue();
    }

    [Fact]
    public void No_Crossing_When_Already_Above_Threshold()
    {
        var t = TensorWith("b-above", tension: 1.0, divinity: 0.0, grief: 0.0,
            intimacy: 0.0, awe: 0.0, fear: 1.0, hope: 0.0, war: 1.0);
        var r = NesEnergySigner.Assemble(t, "s", "n", 0.80, 0.0, 0.0);
        r.TensionThresholdCrossed.Should().BeFalse();
        r.EmergentSceneTriggered.Should().BeFalse();
    }

    [Fact]
    public void Mythology_Crossing_Triggers_Emergence()
    {
        var t = TensorWith("b-myth", tension: 0.0, divinity: 1.0, grief: 0.0,
            intimacy: 0.0, awe: 1.0, fear: 0.0, hope: 0.0, war: 0.0);
        var r = NesEnergySigner.Assemble(t, "s", "n", 0.0, 0.70, 0.0);
        r.MythologyThresholdCrossed.Should().BeTrue();
        r.EmergentSceneTriggered.Should().BeTrue();
    }

    [Fact]
    public void Refuses_Empty_Beat()
    {
        var t = EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Sample("b1", 42), D, E, N);
        var bad = t with { BeatId = "" };
        Action a = () => NesEnergySigner.Assemble(bad, "s", "n", 0, 0, 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.nes.energy|beat-id-empty");
    }

    [Fact]
    public void Refuses_Unsigned_Source_Tensor()
    {
        var draft = EnsEmotionalTensorSigner.Sample("b1", 42);
        Action a = () => NesEnergySigner.Assemble(draft, "s", "n", 0, 0, 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.nes.energy|source-tensor-unsigned");
    }

    [Fact]
    public void Refuses_Out_Of_Range_Prior()
    {
        Action a = () => NesEnergySigner.Assemble(Tensor(), "s", "n", 1.5, 0, 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.nes.energy|tension-prior-out-of-range");
    }

    [Fact]
    public void Refuses_Non_Finite_Prior()
    {
        Action a = () => NesEnergySigner.Assemble(Tensor(), "s", "n", 0, double.NaN, 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.nes.energy|mythology-prior-non-finite");
    }

    [Fact]
    public void Tamper_Posterior_Breaks_Verify()
    {
        var r = NesEnergySigner.Sign(NesEnergySigner.Assemble(Tensor(), "s", "n", 0.1, 0.2, 0.3), D, E, N);
        NesEnergySigner.Verify(r with { TensionPosterior = 0.99 }, E, N).Should().BeFalse();
    }
}
