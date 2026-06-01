using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class CnfNormalizerTests
{
    private static BoolFormula V(string n) => new BoolVar(n);

    [Fact]
    public void ToCnf_SingleVariable_OneClause()
    {
        var r = CnfNormalizer.ToCnf(V("a"));
        Assert.Single(r.Clauses);
        Assert.Equal("a", r.Clauses[0][0].Variable);
        Assert.False(r.Clauses[0][0].Negated);
    }

    [Fact]
    public void ToCnf_DoubleNegation_Eliminated()
    {
        var f = new BoolNot(new BoolNot(V("a")));
        var r = CnfNormalizer.ToCnf(f);
        Assert.Single(r.Clauses);
        Assert.False(r.Clauses[0][0].Negated);
    }

    [Fact]
    public void ToCnf_DeMorganNotAnd_BecomesOrOfNots()
    {
        // NOT (a AND b) -> (NOT a OR NOT b) -> single clause of two negated literals.
        var f = new BoolNot(new BoolAnd(V("a"), V("b")));
        var r = CnfNormalizer.ToCnf(f);
        Assert.Single(r.Clauses);
        Assert.Equal(2, r.Clauses[0].Count);
        Assert.True(r.Clauses[0].All(l => l.Negated));
    }

    [Fact]
    public void ToCnf_Implication_ExpandedAndDistributed()
    {
        // a -> b   becomes   (NOT a OR b)
        var f = new BoolImp(V("a"), V("b"));
        var r = CnfNormalizer.ToCnf(f);
        Assert.Single(r.Clauses);
        Assert.Equal(2, r.Clauses[0].Count);
    }

    [Fact]
    public void ToCnf_Biconditional_ProducesTwoClauses()
    {
        // a <-> b  becomes  (a -> b) AND (b -> a) = (NOT a OR b) AND (NOT b OR a)
        var f = new BoolIff(V("a"), V("b"));
        var r = CnfNormalizer.ToCnf(f);
        Assert.Equal(2, r.Clauses.Count);
    }

    [Fact]
    public void ToCnf_DistributeOrOverAnd_FourClauses()
    {
        // (a AND b) OR (c AND d) -> (a OR c)(a OR d)(b OR c)(b OR d)
        var f = new BoolOr(
            new BoolAnd(V("a"), V("b")),
            new BoolAnd(V("c"), V("d")));
        var r = CnfNormalizer.ToCnf(f);
        Assert.Equal(4, r.Clauses.Count);
    }

    [Fact]
    public void ToCnf_TautologyClause_Dropped()
    {
        // a OR NOT a is a tautology; result should be empty (always true).
        var f = new BoolOr(V("a"), new BoolNot(V("a")));
        var r = CnfNormalizer.ToCnf(f);
        Assert.Empty(r.Clauses);
    }

    [Fact]
    public void ToCnf_DuplicateLiteral_Collapsed()
    {
        // a OR a -> single literal in single clause.
        var f = new BoolOr(V("a"), V("a"));
        var r = CnfNormalizer.ToCnf(f);
        Assert.Single(r.Clauses);
        Assert.Single(r.Clauses[0]);
    }

    [Fact]
    public void ToCnf_NestedNotsAndOps()
    {
        // NOT (a OR (b AND c)) -> NOT a AND (NOT b OR NOT c)
        var f = new BoolNot(new BoolOr(V("a"), new BoolAnd(V("b"), V("c"))));
        var r = CnfNormalizer.ToCnf(f);
        Assert.Equal(2, r.Clauses.Count);
    }

    [Fact]
    public void ToCnf_NullFormula_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => CnfNormalizer.ToCnf(null!));
    }
}
