using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;
using System.Numerics;

namespace IntegrationTests;

public class QuantumStateVectorSimTests
{
    [Fact]
    public void Hadamard_OnSingleQubit_GivesEqualSuperposition()
    {
        var s = QuantumStateVectorSim.Zero(1);
        QuantumStateVectorSim.ApplyH(s, 0, 1);
        var p = QuantumStateVectorSim.Probabilities(s).Probabilities;
        Assert.Equal(0.5, p[0], 9);
        Assert.Equal(0.5, p[1], 9);
    }

    [Fact]
    public void X_Flips_Basis()
    {
        var s = QuantumStateVectorSim.Zero(2);
        QuantumStateVectorSim.ApplyX(s, 0, 2);
        Assert.Equal(Complex.One, s[1]);
    }

    [Fact]
    public void H_Twice_Identity()
    {
        var s = QuantumStateVectorSim.Zero(2);
        QuantumStateVectorSim.ApplyH(s, 1, 2);
        QuantumStateVectorSim.ApplyH(s, 1, 2);
        Assert.True((s[0] - Complex.One).Magnitude < 1e-9);
    }

    [Fact]
    public void Validates_Input()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => QuantumStateVectorSim.Zero(0));
    }
}
