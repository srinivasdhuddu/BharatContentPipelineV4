using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// CNF Boolean formula simplifier. Applies four classical reductions:
///   1. Tautology removal: any clause containing both x and NOT x is dropped.
///   2. Duplicate-literal collapse within each clause.
///   3. Duplicate-clause removal across the formula.
///   4. Unit propagation: if {l} is a clause, remove every clause containing l
///      and strike NOT l from every other clause; iterate to fixed point.
/// Returns the simplified clause set plus the implied unit assignments.
/// Pure projection.
/// </summary>
public static class BooleanFormulaSimplifier
{
    private const string Ns = "VL.cog.bsimp";

    public static SimplifyReport Simplify(IReadOnlyList<IReadOnlyList<int>> clauses)
    {
        ArgumentNullException.ThrowIfNull(clauses);
        var norm = new List<SortedSet<int>>();

        foreach (var c in clauses)
        {
            if (c is null) throw new ArgumentException("Null clause.");
            var set = new SortedSet<int>();
            var taut = false;
            foreach (var lit in c)
            {
                if (lit == 0) throw new ArgumentException("Literal 0 invalid.");
                if (set.Contains(-lit)) { taut = true; break; }
                set.Add(lit);
            }
            if (!taut) norm.Add(set);
        }

        // Deduplicate clauses by canonical key.
        var seen = new HashSet<string>();
        var dedup = new List<SortedSet<int>>();
        foreach (var s in norm)
        {
            var key = string.Join(',', s);
            if (seen.Add(key)) dedup.Add(s);
        }

        // Iterative unit propagation.
        var units = new Dictionary<int, bool>();
        var stable = false;
        var contradiction = false;
        while (!stable)
        {
            stable = true;
            int? unit = null;
            foreach (var c in dedup) { if (c.Count == 1) { unit = c.First(); break; } }
            if (unit is null) break;

            var u = unit.Value;
            var v = Math.Abs(u);
            if (units.TryGetValue(v, out var prior) && prior != (u > 0))
            { contradiction = true; break; }
            units[v] = u > 0;

            var next = new List<SortedSet<int>>();
            foreach (var c in dedup)
            {
                if (c.Contains(u)) continue;
                if (c.Contains(-u))
                {
                    var pruned = new SortedSet<int>(c.Where(l => l != -u));
                    next.Add(pruned);
                }
                else next.Add(c);
            }
            dedup = next;
            stable = false;

            if (dedup.Any(c => c.Count == 0)) { contradiction = true; break; }
        }

        var emitted = new List<IReadOnlyList<int>>();
        foreach (var c in dedup) emitted.Add(c.ToList());

        var reason = $"{Ns}: in_clauses={clauses.Count} out_clauses={emitted.Count} " +
                     $"units={units.Count} contradiction={contradiction}";
        return new SimplifyReport(emitted, units, contradiction, reason);
    }
}

public sealed record SimplifyReport(
    IReadOnlyList<IReadOnlyList<int>> Clauses,
    IReadOnlyDictionary<int, bool> UnitAssignments,
    bool Contradiction,
    string Reason);
