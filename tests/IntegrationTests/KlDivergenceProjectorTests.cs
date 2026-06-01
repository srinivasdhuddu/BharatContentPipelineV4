using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class KlDivergenceProjectorTests
{
    [Fact]
    public void Project_IdenticalDistributions_ZeroDivergence()
    {
        var obs = new[]
        {
            new KlObservation("a", 0.5, 0.5),
            new KlObservation("b", 0.5, 0.5),
        };

        var r = KlDivergenceProjector.Project(obs, smoothing: 0);

        Assert.Equal(0.0, r.Divergence, 6);
        Assert.Equal(0.0, r.JsDivergence, 6);
        Assert.Contains("VL.cog.kl", r.Reason);
    }

    [Fact]
    public void Project_NonIdentical_PositiveDivergence()
    {
        var obs = new[]
        {
            new KlObservation("a", 0.9, 0.1),
            new KlObservation("b", 0.1, 0.9),
        };

        var r = KlDivergenceProjector.Project(obs, smoothing: 0);

        Assert.True(r.Divergence > 0);
        Assert.True(r.JsDivergence > 0);
    }

    [Fact]
    public void Project_JsBoundedByOne()
    {
        // JS divergence (base 2) is in [0,1].
        var obs = new[]
        {
            new KlObservation("a", 1.0, 0.0),
            new KlObservation("b", 0.0, 1.0),
        };

        var r = KlDivergenceProjector.Project(obs, smoothing: 1e-12);

        Assert.InRange(r.JsDivergence, 0.0, 1.0 + 1e-9);
    }

    [Fact]
    public void Project_ZeroQ_HandledViaSmoothing()
    {
        var obs = new[]
        {
            new KlObservation("a", 0.5, 0.0),
            new KlObservation("b", 0.5, 1.0),
        };

        var r = KlDivergenceProjector.Project(obs, smoothing: 1e-6);

        Assert.True(double.IsFinite(r.Divergence));
        Assert.True(r.Divergence > 0);
    }

    [Fact]
    public void Project_RowsRenormalised()
    {
        var obs = new[]
        {
            new KlObservation("a", 2.0, 4.0),
            new KlObservation("b", 2.0, 4.0),
        };

        var r = KlDivergenceProjector.Project(obs, smoothing: 0);

        Assert.Equal(1.0, r.Rows.Sum(x => x.PSmoothed), 6);
        Assert.Equal(1.0, r.Rows.Sum(x => x.QSmoothed), 6);
        Assert.Equal(0.0, r.Divergence, 6);
    }

    [Fact]
    public void Project_NegativeProbability_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new KlObservation("a", -0.1, 0.5));
    }

    [Fact]
    public void Project_EmptyObservations_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            KlDivergenceProjector.Project(Array.Empty<KlObservation>()));
    }

    [Fact]
    public void Project_NullObservations_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => KlDivergenceProjector.Project(null!));
    }

    [Fact]
    public void Project_NegativeSmoothing_Throws()
    {
        var obs = new[] { new KlObservation("a", 1.0, 1.0) };
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            KlDivergenceProjector.Project(obs, smoothing: -1));
    }

    [Fact]
    public void Project_AsymmetricKlMatchesManualCalc()
    {
        // KL(P||Q) for P=[0.5,0.5], Q=[0.25,0.75]: 0.5*log2(2) + 0.5*log2(2/3) = 1 - 0.5*log2(3) ≈ 0.20752
        var obs = new[]
        {
            new KlObservation("a", 0.5, 0.25),
            new KlObservation("b", 0.5, 0.75),
        };

        var r = KlDivergenceProjector.Project(obs, smoothing: 0);

        var expected = 1.0 - 0.5 * Math.Log2(3.0);
        Assert.Equal(expected, r.Divergence, 4);
    }
}
