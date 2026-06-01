using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ConsensusBuilderTests
{
    [Fact]
    public void Build_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => ConsensusBuilder.Build(null!));

    [Fact]
    public void Ballot_EmptyVoter_Throws() =>
        Assert.Throws<ArgumentException>(() => new RankedBallot(" ", new[] { "A" }));

    [Fact]
    public void Ballot_DuplicateCandidate_Throws() =>
        Assert.Throws<ArgumentException>(() => new RankedBallot("v", new[] { "A", "A" }));

    [Fact]
    public void Build_NoBallots_NoWinner()
    {
        var report = ConsensusBuilder.Build(Array.Empty<RankedBallot>());
        Assert.Equal(0, report.BallotCount);
        Assert.Null(report.Winner);
        Assert.Contains("VL.cog.consensus", report.Reason);
    }

    [Fact]
    public void Build_SingleBallot_TopWins()
    {
        var report = ConsensusBuilder.Build(new[]
        {
            new RankedBallot("v1", new[] { "A", "B", "C" }),
        });
        Assert.Equal("A", report.Winner);
        Assert.Equal(2, report.WinnerScore);
    }

    [Fact]
    public void Build_BordaScores()
    {
        // 2 ballots: [A,B,C] and [B,A,C] → A=2+1=3, B=1+2=3, C=0; tie → name asc → A
        var report = ConsensusBuilder.Build(new[]
        {
            new RankedBallot("v1", new[] { "A", "B", "C" }),
            new RankedBallot("v2", new[] { "B", "A", "C" }),
        });
        Assert.Equal("A", report.Winner);
        Assert.Equal(3, report.WinnerScore);
        Assert.Equal(3, report.CandidateCount);
    }

    [Fact]
    public void Build_OmittedCandidate_ScoresZero()
    {
        var report = ConsensusBuilder.Build(new[]
        {
            new RankedBallot("v1", new[] { "A", "B" }),
            new RankedBallot("v2", new[] { "A" }),
        });
        // A: 1 + 0 = 1; B: 0
        Assert.Equal("A", report.Winner);
    }

    [Fact]
    public void Build_RowsRanked()
    {
        var report = ConsensusBuilder.Build(new[]
        {
            new RankedBallot("v1", new[] { "A", "B", "C" }),
        });
        Assert.Equal(1, report.Rows[0].Rank);
        Assert.Equal(2, report.Rows[1].Rank);
        Assert.Equal(3, report.Rows[2].Rank);
    }

    [Fact]
    public void Build_BallotCount()
    {
        var report = ConsensusBuilder.Build(new[]
        {
            new RankedBallot("v1", new[] { "A" }),
            new RankedBallot("v2", new[] { "B" }),
            new RankedBallot("v3", new[] { "A" }),
        });
        Assert.Equal(3, report.BallotCount);
    }

    [Fact]
    public void Build_TieBreakByName()
    {
        var report = ConsensusBuilder.Build(new[]
        {
            new RankedBallot("v1", new[] { "X", "Y" }),
            new RankedBallot("v2", new[] { "Y", "X" }),
        });
        Assert.Equal("X", report.Winner);
    }
}
