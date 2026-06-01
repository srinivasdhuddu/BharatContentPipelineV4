using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class RevivalCandidateRankerTests
{
    [Fact]
    public void Rank_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => RevivalCandidateRanker.Rank(null!));

    [Fact]
    public void Candidate_NegativeLtv_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RevivalCandidate("a", -1, 0.5, 1));

    [Fact]
    public void Candidate_BadProb_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RevivalCandidate("a", 1, 1.5, 1));

    [Fact]
    public void Candidate_NegativeCost_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RevivalCandidate("a", 1, 0.5, -1));

    [Fact]
    public void Rank_Empty_NoRows()
    {
        var report = RevivalCandidateRanker.Rank(Array.Empty<RevivalCandidate>());
        Assert.Equal(0, report.CandidateCount);
        Assert.Null(report.TopCandidate);
        Assert.Contains("VL.cog.revival", report.Reason);
    }

    [Fact]
    public void Rank_ExpectedValueComputed()
    {
        // ev = 0.5 * 100 - 10 = 40
        var report = RevivalCandidateRanker.Rank(new[]
        {
            new RevivalCandidate("a", 100, 0.5, 10),
        });
        Assert.Equal(40, report.Rows[0].ExpectedValue, 5);
    }

    [Fact]
    public void Rank_OrderedByEvDesc()
    {
        var report = RevivalCandidateRanker.Rank(new[]
        {
            new RevivalCandidate("low", 10, 0.1, 0),     // 1
            new RevivalCandidate("high", 100, 0.9, 0),   // 90
        });
        Assert.Equal("high", report.Rows[0].Id);
        Assert.Equal(1, report.Rows[0].Rank);
    }

    [Fact]
    public void Rank_ProfitableCount()
    {
        var report = RevivalCandidateRanker.Rank(new[]
        {
            new RevivalCandidate("good", 100, 0.5, 10),  // 40
            new RevivalCandidate("bad", 10, 0.1, 100),   // -99
        });
        Assert.Equal(1, report.ProfitableCount);
    }

    [Fact]
    public void Rank_TopCandidate()
    {
        var report = RevivalCandidateRanker.Rank(new[]
        {
            new RevivalCandidate("a", 50, 0.5, 0),
            new RevivalCandidate("b", 100, 0.5, 0),
        });
        Assert.Equal("b", report.TopCandidate);
    }

    [Fact]
    public void Rank_TotalEv()
    {
        var report = RevivalCandidateRanker.Rank(new[]
        {
            new RevivalCandidate("a", 100, 1, 0),
            new RevivalCandidate("b", 100, 1, 0),
        });
        Assert.Equal(200, report.TotalExpectedValue, 5);
    }

    [Fact]
    public void Rank_RanksAssigned()
    {
        var report = RevivalCandidateRanker.Rank(new[]
        {
            new RevivalCandidate("c", 30, 1, 0),
            new RevivalCandidate("a", 10, 1, 0),
            new RevivalCandidate("b", 20, 1, 0),
        });
        Assert.Equal(1, report.Rows[0].Rank);
        Assert.Equal("c", report.Rows[0].Id);
        Assert.Equal(3, report.Rows[2].Rank);
    }
}
