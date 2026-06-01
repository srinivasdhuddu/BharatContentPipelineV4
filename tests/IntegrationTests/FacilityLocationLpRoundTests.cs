using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class FacilityLocationLpRoundTests
{
    [Fact]
    public void Solve_AllClientsAssigned_CostFinite()
    {
        // 2 facilities, 3 clients
        double[] open = { 5.0, 4.0 };
        double[,] conn = new double[2, 3] {
            { 1, 1, 10 },
            { 10, 5, 1 },
        };
        var r = FacilityLocationLpRound.Solve(open, conn);
        Assert.True(r.Cost > 0);
        Assert.True(r.OpenFacilities.Count >= 1);
        for (int c = 0; c < 3; c++) Assert.True(r.Assignment[c] >= 0);
    }

    [Fact]
    public void Solve_OneCheapFacility_OpensIt()
    {
        // facility 0 cheap to open + connect; facility 1 expensive
        double[] open = { 1.0, 100.0 };
        double[,] conn = new double[2, 2] {
            { 1, 1 },
            { 50, 50 },
        };
        var r = FacilityLocationLpRound.Solve(open, conn);
        Assert.Single(r.OpenFacilities);
        Assert.Equal(0, r.OpenFacilities[0]);
        // cost = open(1) + 1 + 1 = 3
        Assert.Equal(3.0, r.Cost, 9);
    }

    [Fact]
    public void Solve_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => FacilityLocationLpRound.Solve(null!, new double[1, 1]));
        Assert.Throws<ArgumentNullException>(() => FacilityLocationLpRound.Solve(new double[1], null!));
        Assert.Throws<ArgumentException>(() => FacilityLocationLpRound.Solve(Array.Empty<double>(), new double[1, 1]));
        Assert.Throws<ArgumentException>(() => FacilityLocationLpRound.Solve(new double[2], new double[3, 1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => FacilityLocationLpRound.Solve(new double[] { -1 }, new double[1, 1]));
    }
}
