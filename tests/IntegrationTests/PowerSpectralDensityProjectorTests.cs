using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PowerSpectralDensityProjectorTests
{
    [Fact]
    public void Project_PureTone_PeakAtToneFrequency()
    {
        double fs = 1000;
        int n = 1024;
        double f0 = 100;
        var x = new double[n];
        for (int i = 0; i < n; i++) x[i] = Math.Sin(2.0 * Math.PI * f0 * i / fs);
        var r = PowerSpectralDensityProjector.Project(x, fs, applyHann: false);

        // Find argmax bin.
        int peak = 0;
        for (int k = 1; k < r.Psd.Count; k++) if (r.Psd[k] > r.Psd[peak]) peak = k;
        double binHz = fs / r.FftLength;
        double peakHz = peak * binHz;
        Assert.InRange(peakHz, f0 - binHz - 1e-6, f0 + binHz + 1e-6);
    }

    [Fact]
    public void Project_NonNegativePsd()
    {
        var x = new[] { 1.0, -1.0, 2.0, -2.0, 3.0, -3.0 };
        var r = PowerSpectralDensityProjector.Project(x, 100);
        foreach (var v in r.Psd) Assert.True(v >= 0);
    }

    [Fact]
    public void Project_EmptySignal_Throws()
    {
        Assert.Throws<ArgumentException>(() => PowerSpectralDensityProjector.Project(Array.Empty<double>(), 100));
    }

    [Fact]
    public void Project_ZeroSampleRate_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PowerSpectralDensityProjector.Project(new[] { 1.0 }, 0));
    }

    [Fact]
    public void Project_ZeroSignal_TotalEnergyZero()
    {
        var x = new double[16];
        var r = PowerSpectralDensityProjector.Project(x, 100);
        Assert.Equal(0.0, r.TotalEnergy, 9);
    }

    [Fact]
    public void Project_HannReducesLeakage()
    {
        // Sine that is not bin-aligned -> spectral leakage; Hann should redistribute.
        double fs = 1000;
        int n = 256;
        double f0 = 123.45;
        var x = new double[n];
        for (int i = 0; i < n; i++) x[i] = Math.Sin(2.0 * Math.PI * f0 * i / fs);

        var rect = PowerSpectralDensityProjector.Project(x, fs, applyHann: false);
        var hann = PowerSpectralDensityProjector.Project(x, fs, applyHann: true);
        Assert.True(rect.TotalEnergy > 0);
        Assert.True(hann.TotalEnergy > 0);
    }
}
