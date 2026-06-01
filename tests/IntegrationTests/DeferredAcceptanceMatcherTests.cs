using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class DeferredAcceptanceMatcherTests
{
    private static IReadOnlyDictionary<string, IReadOnlyList<string>> P(params (string K, string[] V)[] pairs)
    {
        var d = new Dictionary<string, IReadOnlyList<string>>();
        foreach (var (k, v) in pairs) d[k] = v;
        return d;
    }

    [Fact]
    public void Match_SimpleSymmetric_ProducesStableMatching()
    {
        var prop = P(("p1", new[] { "r1", "r2" }), ("p2", new[] { "r2", "r1" }));
        var rev = P(("r1", new[] { "p1", "p2" }), ("r2", new[] { "p2", "p1" }));
        var r = DeferredAcceptanceMatcher.Match(prop, rev);
        Assert.Equal(2, r.Pairs.Count);
        Assert.Contains(r.Pairs, p => p.ProposerId == "p1" && p.ReviewerId == "r1");
        Assert.Contains(r.Pairs, p => p.ProposerId == "p2" && p.ReviewerId == "r2");
    }

    [Fact]
    public void Match_Conflict_ProposerOptimal()
    {
        // Both proposers want r1. r1 prefers p2. Result: p2-r1, p1-r2.
        var prop = P(("p1", new[] { "r1", "r2" }), ("p2", new[] { "r1", "r2" }));
        var rev = P(("r1", new[] { "p2", "p1" }), ("r2", new[] { "p1", "p2" }));
        var r = DeferredAcceptanceMatcher.Match(prop, rev);
        Assert.Contains(r.Pairs, p => p.ProposerId == "p2" && p.ReviewerId == "r1");
        Assert.Contains(r.Pairs, p => p.ProposerId == "p1" && p.ReviewerId == "r2");
    }

    [Fact]
    public void Match_NoBlockingPair()
    {
        var prop = P(("p1", new[] { "r1", "r2", "r3" }),
                     ("p2", new[] { "r1", "r3", "r2" }),
                     ("p3", new[] { "r2", "r1", "r3" }));
        var rev = P(("r1", new[] { "p2", "p1", "p3" }),
                    ("r2", new[] { "p3", "p1", "p2" }),
                    ("r3", new[] { "p1", "p2", "p3" }));
        var r = DeferredAcceptanceMatcher.Match(prop, rev);
        Assert.Equal(3, r.Pairs.Count);

        // Verify no blocking pair: there is no (p,r) with p prefers r over current AND r prefers p over current.
        var pToR = r.Pairs.ToDictionary(x => x.ProposerId, x => x.ReviewerId);
        var rToP = r.Pairs.ToDictionary(x => x.ReviewerId, x => x.ProposerId);
        foreach (var p in prop.Keys)
        {
            foreach (var altR in prop[p])
            {
                if (altR == pToR[p]) break;
                // p prefers altR over current.
                var pAtAlt = rToP[altR];
                var ranks = rev[altR];
                Assert.True(ranks.ToList().IndexOf(pAtAlt) < ranks.ToList().IndexOf(p),
                    $"Blocking pair: {p}-{altR}");
            }
        }
    }

    [Fact]
    public void Match_FewerReviewersThanProposers_LeavesUnmatched()
    {
        var prop = P(("p1", new[] { "r1" }), ("p2", new[] { "r1" }));
        var rev = P(("r1", new[] { "p1", "p2" }));
        var r = DeferredAcceptanceMatcher.Match(prop, rev);
        Assert.Single(r.Pairs);
        Assert.Single(r.UnmatchedProposers);
        Assert.Equal("p2", r.UnmatchedProposers[0]);
    }

    [Fact]
    public void Match_ReviewerExcludesProposer_NotMatched()
    {
        // r1 only ranks p2 - p1 is unacceptable.
        var prop = P(("p1", new[] { "r1" }), ("p2", new[] { "r1" }));
        var rev = P(("r1", new[] { "p2" }));
        var r = DeferredAcceptanceMatcher.Match(prop, rev);
        Assert.Single(r.Pairs);
        Assert.Equal("p2", r.Pairs[0].ProposerId);
        Assert.Contains("p1", r.UnmatchedProposers);
    }

    [Fact]
    public void Match_RoundsCounted()
    {
        var prop = P(("p1", new[] { "r1" }));
        var rev = P(("r1", new[] { "p1" }));
        var r = DeferredAcceptanceMatcher.Match(prop, rev);
        Assert.True(r.Rounds >= 1);
    }

    [Fact]
    public void Match_NullProposerPrefs_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            DeferredAcceptanceMatcher.Match(null!,
                P(("r", new[] { "p" }))));
    }

    [Fact]
    public void Match_NullReviewerPrefs_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            DeferredAcceptanceMatcher.Match(P(("p", new[] { "r" })), null!));
    }

    [Fact]
    public void Match_EmptyProposers_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            DeferredAcceptanceMatcher.Match(
                new Dictionary<string, IReadOnlyList<string>>(),
                P(("r", new[] { "p" }))));
    }

    [Fact]
    public void Match_ReasonContainsNamespace()
    {
        var prop = P(("p1", new[] { "r1" }));
        var rev = P(("r1", new[] { "p1" }));
        var r = DeferredAcceptanceMatcher.Match(prop, rev);
        Assert.Contains("VL.cog.galeshapley", r.Reason);
    }
}
