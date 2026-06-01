using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class VoronoiDiagramFortuneTests
{
    [Fact]
    public void TwoSites_Bisected()
    {
        var sites = new (double, double)[] { (0, 5), (10, 5) };
        var r = VoronoiDiagramFortune.Compute(sites, width: 11, height: 11, scaleX: 1, scaleY: 1);
        Assert.Equal(0, r.Assignment[0, 5]);
        Assert.Equal(1, r.Assignment[10, 5]);
    }

    [Fact]
    public void Each_Site_OwnsItsOwnPosition()
    {
        var sites = new (double, double)[] { (1, 1), (8, 8), (1, 8) };
        var r = VoronoiDiagramFortune.Compute(sites, 10, 10);
        Assert.Equal(0, r.Assignment[1, 1]);
        Assert.Equal(1, r.Assignment[8, 8]);
        Assert.Equal(2, r.Assignment[1, 8]);
    }

    [Fact]
    public void Validates_Input()
    {
        Assert.Throws<ArgumentException>(() => VoronoiDiagramFortune.Compute(Array.Empty<(double, double)>(), 5, 5));
    }
}
