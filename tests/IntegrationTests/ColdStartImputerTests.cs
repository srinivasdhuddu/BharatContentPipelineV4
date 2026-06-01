using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ColdStartImputerTests
{
    private static List<ColdStartUser> Users() => new()
    {
        new ColdStartUser("u1", "young",
            new Dictionary<string, double?> { ["age"] = 22, ["spend"] = 10 }),
        new ColdStartUser("u2", "young",
            new Dictionary<string, double?> { ["age"] = 24, ["spend"] = null }),
        new ColdStartUser("u3", "old",
            new Dictionary<string, double?> { ["age"] = null, ["spend"] = 50 }),
    };

    [Fact]
    public void Impute_ObservedRowMarkedNotImputed()
    {
        var r = ColdStartImputer.Impute(Users());
        var row = r.Rows.Single(x => x.UserId == "u1" && x.Feature == "age");
        Assert.False(row.Imputed);
        Assert.Equal("observed", row.Source);
        Assert.Equal(22, row.Value, 6);
    }

    [Fact]
    public void Impute_FillsCohortMeanWhenAvailable()
    {
        var r = ColdStartImputer.Impute(Users());
        var row = r.Rows.Single(x => x.UserId == "u2" && x.Feature == "spend");
        Assert.True(row.Imputed);
        Assert.Equal("cohort", row.Source);
        Assert.Equal(10, row.Value, 6);
    }

    [Fact]
    public void Impute_FallsBackToGlobalWhenCohortMissing()
    {
        var r = ColdStartImputer.Impute(Users());
        var row = r.Rows.Single(x => x.UserId == "u3" && x.Feature == "age");
        Assert.True(row.Imputed);
        Assert.Equal("global", row.Source);
        Assert.Equal(23, row.Value, 6); // mean(22, 24)
    }

    [Fact]
    public void Impute_CountsImputedAndFallbacks()
    {
        var r = ColdStartImputer.Impute(Users());
        Assert.Equal(2, r.ImputedCount);
        Assert.Equal(1, r.CohortFallbackCount);
        Assert.Equal(1, r.GlobalFallbackCount);
    }

    [Fact]
    public void Impute_RowCountIsUsersTimesFeatures()
    {
        var r = ColdStartImputer.Impute(Users());
        Assert.Equal(3 * 2, r.Rows.Count);
    }

    [Fact]
    public void Impute_FeatureAndUserCounts()
    {
        var r = ColdStartImputer.Impute(Users());
        Assert.Equal(3, r.UserCount);
        Assert.Equal(2, r.FeatureCount);
    }

    [Fact]
    public void Impute_AllMissingFeatureUsesZero()
    {
        var users = new[]
        {
            new ColdStartUser("u1", "c",
                new Dictionary<string, double?> { ["x"] = null }),
        };
        var r = ColdStartImputer.Impute(users);
        var row = r.Rows.Single();
        Assert.True(row.Imputed);
        Assert.Equal("zero", row.Source);
        Assert.Equal(0, row.Value, 6);
    }

    [Fact]
    public void Impute_ReasonContainsNamespace()
    {
        var r = ColdStartImputer.Impute(Users());
        Assert.Contains("VL.cog.coldstart", r.Reason);
    }

    [Fact]
    public void Impute_RejectsEmpty()
    {
        Assert.Throws<ArgumentException>(() =>
            ColdStartImputer.Impute(Array.Empty<ColdStartUser>()));
    }

    [Fact]
    public void User_RejectsEmptyFeatures()
    {
        Assert.Throws<ArgumentException>(() =>
            new ColdStartUser("u1", "c", new Dictionary<string, double?>()));
    }
}
