using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;
using System.Numerics;

namespace IntegrationTests;

public class FastFourierTransformIterativeTests
{
    [Fact]
    public void Forward_Impulse_ReturnsAllOnes()
    {
        // Delta at 0 -> spectrum is constant 1.
        var x = new[] { Complex.One, Complex.Zero, Complex.Zero, Complex.Zero };
        var r = FastFourierTransformIterative.Forward(x);
        for (int k = 0; k < 4; k++)
        {
            Assert.Equal(1.0, r.Spectrum[k].Real, 9);
            Assert.Equal(0.0, r.Spectrum[k].Imaginary, 9);
        }
    }

    [Fact]
    public void Forward_Inverse_RoundTrip()
    {
        var x = new Complex[8];
        for (int i = 0; i < 8; i++) x[i] = new Complex(i, 0);
        var X = FastFourierTransformIterative.Forward(x).Spectrum;
        var y = FastFourierTransformIterative.Inverse(X).Spectrum;
        for (int i = 0; i < 8; i++)
        {
            Assert.Equal(x[i].Real, y[i].Real, 9);
            Assert.Equal(0.0, y[i].Imaginary, 9);
        }
    }

    [Fact]
    public void Forward_ComplexExponential_ConcentratesAtFreq()
    {
        // x[n] = exp(2 pi i k n / N) for k=2, N=8 -> spectrum spike at k=2.
        int N = 8, k = 2;
        var x = new Complex[N];
        for (int n = 0; n < N; n++)
            x[n] = Complex.Exp(new Complex(0, 2 * Math.PI * k * n / N));
        var r = FastFourierTransformIterative.Forward(x);
        Assert.Equal(8.0, r.Spectrum[k].Real, 6);
        for (int j = 0; j < N; j++) if (j != k)
                Assert.True(r.Spectrum[j].Magnitude < 1e-9);
    }

    [Fact]
    public void Forward_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => FastFourierTransformIterative.Forward(null!));
        Assert.Throws<ArgumentException>(() => FastFourierTransformIterative.Forward(Array.Empty<Complex>()));
        Assert.Throws<ArgumentException>(() => FastFourierTransformIterative.Forward(new Complex[3]));
    }
}
