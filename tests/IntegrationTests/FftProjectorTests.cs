using System;
using System.Collections.Generic;
using System.Numerics;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class FftProjectorTests
{
    [Fact]
    public void Forward_DcSignal_HasOnlyDcComponent()
    {
        // x = [1,1,1,1] -> X = [4,0,0,0].
        var input = new[] { Complex.One, Complex.One, Complex.One, Complex.One };
        var r = FftProjector.Forward(input);
        Assert.Equal(4.0, r.Output[0].Real, 9);
        Assert.Equal(0.0, r.Output[1].Magnitude, 9);
        Assert.Equal(0.0, r.Output[2].Magnitude, 9);
        Assert.Equal(0.0, r.Output[3].Magnitude, 9);
    }

    [Fact]
    public void Forward_Impulse_AllEqualMagnitudeOne()
    {
        // x = [1,0,0,0] -> X = [1,1,1,1].
        var input = new[] { Complex.One, Complex.Zero, Complex.Zero, Complex.Zero };
        var r = FftProjector.Forward(input);
        for (var k = 0; k < 4; k++)
            Assert.Equal(1.0, r.Output[k].Magnitude, 9);
    }

    [Fact]
    public void InverseOfForward_RecoversInput()
    {
        var input = new[]
        {
            new Complex(1, 0), new Complex(2, 0),
            new Complex(3, 0), new Complex(4, 0),
            new Complex(5, 0), new Complex(6, 0),
            new Complex(7, 0), new Complex(8, 0),
        };
        var fwd = FftProjector.Forward(input);
        var inv = FftProjector.Inverse(fwd.Output);
        for (var i = 0; i < input.Length; i++)
        {
            Assert.Equal(input[i].Real, inv.Output[i].Real, 9);
            Assert.Equal(input[i].Imaginary, inv.Output[i].Imaginary, 9);
        }
    }

    [Fact]
    public void Forward_LengthEightStages_IsThree()
    {
        var input = new Complex[8];
        for (var i = 0; i < 8; i++) input[i] = Complex.Zero;
        input[0] = Complex.One;
        var r = FftProjector.Forward(input);
        Assert.Equal(3, r.Stages);
        Assert.Equal(8, r.Length);
    }

    [Fact]
    public void Forward_PureSinusoid_HasTwoBins()
    {
        // x_n = cos(2*pi*1*n/N) -> energy at k=1 and k=N-1.
        var n = 8;
        var input = new Complex[n];
        for (var i = 0; i < n; i++)
            input[i] = new Complex(Math.Cos(2 * Math.PI * i / n), 0);
        var r = FftProjector.Forward(input);
        Assert.True(r.Output[1].Magnitude > 1.0);
        Assert.True(r.Output[n - 1].Magnitude > 1.0);
        Assert.True(r.Output[2].Magnitude < 1e-9);
    }

    [Fact]
    public void Forward_NonPowerOfTwo_Throws()
    {
        var input = new[] { Complex.One, Complex.One, Complex.One };
        Assert.Throws<ArgumentException>(() => FftProjector.Forward(input));
    }

    [Fact]
    public void Forward_Empty_Throws()
    {
        Assert.Throws<ArgumentException>(() => FftProjector.Forward(Array.Empty<Complex>()));
    }

    [Fact]
    public void Forward_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => FftProjector.Forward(null!));
    }

    [Fact]
    public void Forward_LengthOne_PassesThrough()
    {
        var r = FftProjector.Forward(new[] { new Complex(7, 3) });
        Assert.Equal(7.0, r.Output[0].Real, 12);
        Assert.Equal(3.0, r.Output[0].Imaginary, 12);
    }

    [Fact]
    public void Inverse_FlagsIsInverse()
    {
        var r = FftProjector.Inverse(new[] { Complex.One, Complex.One });
        Assert.True(r.IsInverse);
        Assert.Contains("VL.cog.fft", r.Reason);
    }
}
