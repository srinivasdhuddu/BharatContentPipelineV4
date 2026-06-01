using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class DpllSatSolverTests
{
    private static IReadOnlyList<IReadOnlyList<int>> Cnf(params int[][] cs) => cs;

    [Fact]
    public void Solve_TrivialUnit_Sat()
    {
        var r = DpllSatSolver.Solve(Cnf(new[] { 1 }));
        Assert.True(r.Satisfiable);
        Assert.True(r.Assignment![1]);
    }

    [Fact]
    public void Solve_Contradiction_Unsat()
    {
        var r = DpllSatSolver.Solve(Cnf(new[] { 1 }, new[] { -1 }));
        Assert.False(r.Satisfiable);
        Assert.Null(r.Assignment);
    }

    [Fact]
    public void Solve_Implication_Sat()
    {
        // (NOT 1 OR 2) AND (1) -> 1=true, 2=true.
        var r = DpllSatSolver.Solve(Cnf(new[] { -1, 2 }, new[] { 1 }));
        Assert.True(r.Satisfiable);
        Assert.True(r.Assignment![1]);
        Assert.True(r.Assignment![2]);
    }

    [Fact]
    public void Solve_PigeonholeOne_Sat()
    {
        // (1 OR 2) AND (NOT 1 OR NOT 2)
        var r = DpllSatSolver.Solve(Cnf(new[] { 1, 2 }, new[] { -1, -2 }));
        Assert.True(r.Satisfiable);
    }

    [Fact]
    public void Solve_AllPositive_AllTrue()
    {
        var r = DpllSatSolver.Solve(Cnf(new[] { 1 }, new[] { 2 }, new[] { 3 }));
        Assert.True(r.Satisfiable);
        Assert.True(r.Assignment![1]);
        Assert.True(r.Assignment![2]);
        Assert.True(r.Assignment![3]);
    }

    [Fact]
    public void Solve_PureLiteral_Eliminated()
    {
        // var 3 appears only positively -> set true.
        var r = DpllSatSolver.Solve(Cnf(new[] { 1, 3 }, new[] { -1, 2, 3 }));
        Assert.True(r.Satisfiable);
    }

    [Fact]
    public void Solve_3SatHard_DetectsUnsat()
    {
        // (a OR b) AND (a OR NOT b) AND (NOT a OR c) AND (NOT a OR NOT c)
        // forces a=true (from first two) then NOT a (from last two) -> UNSAT.
        var r = DpllSatSolver.Solve(Cnf(
            new[] { 1, 2 }, new[] { 1, -2 }, new[] { -1, 3 }, new[] { -1, -3 }));
        Assert.False(r.Satisfiable);
    }

    [Fact]
    public void Solve_AssignmentSatisfiesEveryClause()
    {
        var clauses = Cnf(new[] { 1, -2, 3 }, new[] { -1, 2 }, new[] { 2, 3 });
        var r = DpllSatSolver.Solve(clauses);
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
    public void Solve_NullClauses_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => DpllSatSolver.Solve(null!));
    }

    [Fact]
    public void Solve_LiteralZero_Throws()
    {
        Assert.Throws<ArgumentException>(() => DpllSatSolver.Solve(Cnf(new[] { 0 })));
    }
}
