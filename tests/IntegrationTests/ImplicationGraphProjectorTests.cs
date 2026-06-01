using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ImplicationGraphProjectorTests
{
    private static IReadOnlyList<IReadOnlyList<int>> C(params int[][] cs) => cs;

    [Fact]
    public void Solve_Trivial_Sat()
    {
        // (a OR b)
        var r = ImplicationGraphProjector.Solve(2, C(new[] { 1, 2 }));
        Assert.True(r.Satisfiable);
    }

    [Fact]
    public void Solve_UnsatTwoSat_Detected()
    {
        // (a) AND (NOT a) encoded as unit clauses.
        var r = ImplicationGraphProjector.Solve(1, C(new[] { 1 }, new[] { -1 }));
        Assert.False(r.Satisfiable);
        Assert.Null(r.Assignment);
    }

    [Fact]
    public void Solve_ImplicationCycle_Sat()
    {
        // (NOT a OR b) AND (NOT b OR a)  =>  a <=> b. Both true or both false.
        var r = ImplicationGraphProjector.Solve(2, C(new[] { -1, 2 }, new[] { -2, 1 }));
        Assert.True(r.Satisfiable);
        Assert.Equal(r.Assignment![1], r.Assignment![2]);
    }

    [Fact]
    public void Solve_ChainOfImplications_AssignsConsistent()
    {
        // (NOT 1 OR 2)(NOT 2 OR 3)(1) -> 1,2,3 all true.
        var r = ImplicationGraphProjector.Solve(3,
            C(new[] { -1, 2 }, new[] { -2, 3 }, new[] { 1 }));
        Assert.True(r.Satisfiable);
        Assert.True(r.Assignment![1]);
        Assert.True(r.Assignment![2]);
        Assert.True(r.Assignment![3]);
    }

    [Fact]
    public void Solve_AssignmentSatisfiesAllClauses()
    {
        var clauses = C(new[] { 1, 2 }, new[] { -1, 3 }, new[] { -2, -3 }, new[] { 1, -3 });
        var r = ImplicationGraphProjector.Solve(3, clauses);
        Assert.True(r.Satisfiable);
        foreach (var c in clauses)
        {
            var sat = false;
            foreach (var lit in c)
            {
                var v = Math.Abs(lit);
                if (r.Assignment![v] == lit > 0) { sat = true; break; }
            }
            Assert.True(sat);
        }
    }

    [Fact]
    public void Solve_DisjointClauses_Sat()
    {
        var r = ImplicationGraphProjector.Solve(4, C(new[] { 1, 2 }, new[] { 3, 4 }));
        Assert.True(r.Satisfiable);
    }

    [Fact]
    public void Solve_ZeroVars_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ImplicationGraphProjector.Solve(0, C()));
    }

    [Fact]
    public void Solve_NullClauses_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ImplicationGraphProjector.Solve(2, null!));
    }

    [Fact]
    public void Solve_TernaryClause_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ImplicationGraphProjector.Solve(3, C(new[] { 1, 2, 3 })));
    }

    [Fact]
    public void Solve_OutOfRangeLiteral_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ImplicationGraphProjector.Solve(2, C(new[] { 1, 5 })));
    }
}
