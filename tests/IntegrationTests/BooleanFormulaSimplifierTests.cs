using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class BooleanFormulaSimplifierTests
{
    private static IReadOnlyList<IReadOnlyList<int>> Cnf(params int[][] cs) => cs;

    [Fact]
    public void Simplify_TautologyClause_Removed()
    {
        var r = BooleanFormulaSimplifier.Simplify(Cnf(new[] { 1, -1 }, new[] { 2 }));
        // Tautology dropped, then {2} unit-propagates leaving empty clause set.
        Assert.Empty(r.Clauses);
        Assert.True(r.UnitAssignments[2]);
    }

    [Fact]
    public void Simplify_DuplicateLiterals_Collapsed()
    {
        var r = BooleanFormulaSimplifier.Simplify(Cnf(new[] { 1, 2, 1 }));
        Assert.Single(r.Clauses);
        Assert.Equal(2, r.Clauses[0].Count);
    }

    [Fact]
    public void Simplify_DuplicateClauses_Removed()
    {
        var r = BooleanFormulaSimplifier.Simplify(Cnf(new[] { 1, 2 }, new[] { 1, 2 }));
        Assert.Single(r.Clauses);
    }

    [Fact]
    public void Simplify_UnitPropagation_Cascades()
    {
        // {1} and {-1, 2} -> propagate 1, leaves {2} -> propagate 2.
        var r = BooleanFormulaSimplifier.Simplify(Cnf(new[] { 1 }, new[] { -1, 2 }));
        Assert.True(r.UnitAssignments[1]);
        Assert.True(r.UnitAssignments[2]);
        Assert.Empty(r.Clauses);
    }

    [Fact]
    public void Simplify_Contradiction_Flagged()
    {
        var r = BooleanFormulaSimplifier.Simplify(Cnf(new[] { 1 }, new[] { -1 }));
        Assert.True(r.Contradiction);
    }

    [Fact]
    public void Simplify_NoUnit_NoChange()
    {
        var input = Cnf(new[] { 1, 2 }, new[] { -1, 3 });
        var r = BooleanFormulaSimplifier.Simplify(input);
        Assert.Equal(2, r.Clauses.Count);
        Assert.Empty(r.UnitAssignments);
    }

    [Fact]
    public void Simplify_OnlyTautologies_EmptyResult()
    {
        var r = BooleanFormulaSimplifier.Simplify(Cnf(new[] { 1, -1 }, new[] { 2, -2 }));
        Assert.Empty(r.Clauses);
    }

    [Fact]
    public void Simplify_NegativeUnit_Recorded()
    {
        var r = BooleanFormulaSimplifier.Simplify(Cnf(new[] { -1 }));
        Assert.False(r.UnitAssignments[1]);
    }

    [Fact]
    public void Simplify_NullClauses_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => BooleanFormulaSimplifier.Simplify(null!));
    }

    [Fact]
    public void Simplify_LiteralZero_Throws()
    {
        Assert.Throws<ArgumentException>(() => BooleanFormulaSimplifier.Simplify(Cnf(new[] { 0 })));
    }
}
