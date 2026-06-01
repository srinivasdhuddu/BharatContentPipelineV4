using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class SpectralFilterBankTests
{
    private static double[] Sine(int n, double freqHz, double fs)
    {
        var x = new double[n];
        for (int i = 0; i < n; i++) x[i] = Math.Sin(2.0 * Math.PI * freqHz * i / fs);
        return x;
    }

    [Fact]
    public void Project_PureTone_EnergyConcentratesInBand()
    {
        double fs = 1000;
        var x = Sine(1024, 100, fs);
        var bands = new (double, double)[] { (0, 50), (50, 150), (150, 500) };
        var r = SpectralFilterBank.Project(x, fs, bands);
        Assert.True(r.Bands[1].Energy > r.Bands[0].Energy);
        Assert.True(r.Bands[1].Energy > r.Bands[2].Energy);
    }

    [Fact]
    public void Project_Validates_BandRanges()
    {
        var x = new double[] { 1, 2, 3, 4 };
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SpectralFilterBank.Project(x, 1000, new (double, double)[] { (-1, 100) }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SpectralFilterBank.Project(x, 1000, new (double, double)[] { (200, 100) })); // hi <= lo
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SpectralFilterBank.Project(x, 1000, new (double, double)[] { (0, 600) })); // beyond nyquist
    }

    [Fact]
    public void Project_Validates_SampleRate()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SpectralFilterBank.Project(new[] { 1.0 }, 0, new (double, double)[] { (0, 1) }));
    }

    [Fact]
    public void Project_EmptyBands_ReturnsEmpty()
    {
        var r = SpectralFilterBank.Project(new[] { 1.0, 2.0 }, 100, Array.Empty<(double, double)>());
        Assert.Empty(r.Bands);
    }

    [Fact]
    public void Project_NonNegativeEnergyValues()
    {
        double fs = 8000;
        var x = Sine(512, 1000, fs);
        var bands = new (double, double)[] { (0, 1000), (1000, 2000), (2000, 4000) };
        var r = SpectralFilterBank.Project(x, fs, bands);
        Assert.All(r.Bands, b => Assert.True(b.Energy >= 0));
    }
}
