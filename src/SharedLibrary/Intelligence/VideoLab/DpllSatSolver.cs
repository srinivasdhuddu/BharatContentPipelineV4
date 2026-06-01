using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Davis-Putnam-Logemann-Loveland (DPLL) SAT solver.
/// Clauses are lists of non-zero ints: positive = variable v, negative = NOT v.
/// Algorithm: unit propagation, pure-literal elimination, then split on the
/// first unassigned variable. Returns SAT with a witness assignment, or UNSAT.
/// Pure projection - bounded recursion depth = number of variables.
/// </summary>
public static class DpllSatSolver
{
    private const string Ns = "VL.cog.dpll";

    public static SatReport Solve(IReadOnlyList<IReadOnlyList<int>> clauses)
    {
        ArgumentNullException.ThrowIfNull(clauses);
        var working = new List<HashSet<int>>();
        var maxVar = 0;
        foreach (var c in clauses)
        {
            if (c is null) throw new ArgumentException("Null clause.");
            var set = new HashSet<int>();
            foreach (var lit in c)
            {
                if (lit == 0) throw new ArgumentException("Literal 0 is invalid.");
                if (set.Contains(-lit)) { set = null!; break; } // tautology
                set.Add(lit);
                if (Math.Abs(lit) > maxVar) maxVar = Math.Abs(lit);
            }
            if (set is not null) working.Add(set);
        }

        var assign = new Dictionary<int, bool>();
        var sat = DpllStep(working, assign);
        var reason = $"{Ns}: vars={maxVar} input_clauses={clauses.Count} sat={sat}";
        return new SatReport(sat, sat ? new Dictionary<int, bool>(assign) : null, maxVar, reason);
    }

    private static bool DpllStep(List<HashSet<int>> clauses, Dictionary<int, bool> assign)
    {
        // Unit propagation.
        while (true)
        {
            HashSet<int>? unit = null;
            foreach (var c in clauses) { if (c.Count == 1) { unit = c; break; } }
            if (unit is null) break;
            var lit = unit.First();
            if (!Propagate(clauses, assign, lit)) return false;
        }

        if (clauses.Count == 0) return true;
        if (clauses.Any(c => c.Count == 0)) return false;

        // Pure-literal elimination.
        var polarity = new Dictionary<int, int>(); // var -> sign bitmask: 1=pos seen, 2=neg seen
        foreach (var c in clauses)
        {
            foreach (var lit in c)
            {
                var v = Math.Abs(lit);
                var bit = lit > 0 ? 1 : 2;
                polarity[v] = polarity.TryGetValue(v, out var p) ? (p | bit) : bit;
            }
        }
        foreach (var (v, p) in polarity)
        {
            if (p == 1 || p == 2)
            {
                var lit = p == 1 ? v : -v;
                if (!Propagate(clauses, assign, lit)) return false;
            }
        }

        if (clauses.Count == 0) return true;
        if (clauses.Any(c => c.Count == 0)) return false;

        // Branch on first literal.
        var pivotLit = clauses[0].First();
        var pivot = Math.Abs(pivotLit);

        var snapshotClauses = Clone(clauses);
        var snapshotAssign = new Dictionary<int, bool>(assign);
        if (Propagate(clauses, assign, pivot) && DpllStep(clauses, assign)) return true;

        clauses.Clear(); clauses.AddRange(snapshotClauses);
        assign.Clear(); foreach (var kv in snapshotAssign) assign[kv.Key] = kv.Value;

        if (Propagate(clauses, assign, -pivot) && DpllStep(clauses, assign)) return true;
        return false;
    }

    private static bool Propagate(List<HashSet<int>> clauses, Dictionary<int, bool> assign, int lit)
    {
        var v = Math.Abs(lit);
        var truth = lit > 0;
        if (assign.TryGetValue(v, out var prior) && prior != truth) return false;
        assign[v] = truth;

        for (var i = clauses.Count - 1; i >= 0; i--)
        {
            if (clauses[i].Contains(lit)) clauses.RemoveAt(i);
            else if (clauses[i].Contains(-lit)) clauses[i] = new HashSet<int>(clauses[i].Where(l => l != -lit));
        }
        return true;
    }

    private static List<HashSet<int>> Clone(List<HashSet<int>> src)
    {
        var copy = new List<HashSet<int>>(src.Count);
        foreach (var c in src) copy.Add(new HashSet<int>(c));
        return copy;
    }
}

public sealed record SatReport(
    bool Satisfiable,
    IReadOnlyDictionary<int, bool>? Assignment,
    int VariableCount,
    string Reason);
