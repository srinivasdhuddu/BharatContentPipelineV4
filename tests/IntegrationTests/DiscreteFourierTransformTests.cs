using System;
using System.Linq;
using System.Numerics;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class DiscreteFourierTransformTests
{
    [Fact]
    public void Forward_ConstantSignal_ConcentratesAtDc()
    {
        var x = Enumerable.Repeat(new Complex(2.0, 0), 5).ToArray();
        var r = DiscreteFourierTransform.Forward(x);
        Assert.Equal(10.0, r.Spectrum[0].Real, 9);
        for (int k = 1; k < 5; k++)
            Assert.True(r.Spectrum[k].Magnitude < 1e-9);
    }

    [Fact]
    public void Forward_Then_Inverse_Roundtrip()
    {
        var x = new[] { new Complex(1, 0), new Complex(2, 0), new Complex(3, 0), new Complex(4, 0), new Complex(5, 0) };
        var fwd = DiscreteFourierTransform.Forward(x);
        var inv = DiscreteFourierTransform.Inverse(fwd.Spectrum);
        for (int i = 0; i < x.Length; i++)
        {
            Assert.Equal(x[i].Real, inv.Spectrum[i].Real, 9);
            Assert.Equal(x[i].Imaginary, inv.Spectrum[i].Imaginary, 9);
        }
    }

    [Fact]
    public void Forward_NonPowerOfTwoLength_Works()
    {
        // FftProjector requires power of 2 - DFT must work for N=7.
        var x = Enumerable.Range(0, 7).Select(i => new Complex(i, 0)).ToArray();
        var r = DiscreteFourierTransform.Forward(x);
        Assert.Equal(7, r.Length);
        Assert.Equal(21.0, r.Spectrum[0].Real, 9); // sum 0..6 = 21
    }

    [Fact]
    public void Forward_EmptyInput_Throws()
    {
        Assert.Throws<ArgumentException>(() => DiscreteFourierTransform.Forward(Array.Empty<Complex>()));
    }

    [Fact]
    public void Forward_MatchesFftProjector_OnPowerOfTwo()
    {
        var x = new[] { new Complex(1, 0), new Complex(2, 0), new Complex(3, 0), new Complex(4, 0) };
        var dft = DiscreteFourierTransform.Forward(x).Spectrum;
        var fft = FftProjector.Forward(x).Output;
        for (int k = 0; k < 4; k++)
        {
            Assert.Equal(dft[k].Real, fft[k].Real, 8);
            Assert.Equal(dft[k].Imaginary, fft[k].Imaginary, 8);
        }
    }
}
