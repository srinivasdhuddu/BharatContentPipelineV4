using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Conjunctive Normal Form normalizer for propositional formulae.
/// Pipeline: eliminate biconditional and implication -&gt; push negations inward
/// (NNF via De Morgan and double-negation elimination) -&gt; distribute OR over AND.
/// Output is a flat conjunction of disjunctions of literals. Pure projection.
/// </summary>
public static class CnfNormalizer
{
    private const string Ns = "VL.cog.cnf";

    public static CnfReport ToCnf(BoolFormula formula)
    {
        ArgumentNullException.ThrowIfNull(formula);
        var noIff = ElimIff(formula);
        var noImp = ElimImp(noIff);
        var nnf = PushNot(noImp, false);
        var clauses = Distribute(nnf);

        // Deduplicate literals within each clause and drop tautologies.
        var cleaned = new List<IReadOnlyList<CnfLiteral>>();
        foreach (var c in clauses)
        {
            var seen = new HashSet<(string V, bool Neg)>();
            var taut = false;
            foreach (var l in c)
            {
                if (seen.Contains((l.Variable, !l.Negated))) { taut = true; break; }
                seen.Add((l.Variable, l.Negated));
            }
            if (taut) continue;
            cleaned.Add(seen.Select(s => new CnfLiteral(s.V, s.Neg)).ToList());
        }

        var reason = $"{Ns}: clauses={cleaned.Count}";
        return new CnfReport(cleaned, cleaned.Count, reason);
    }

    private static BoolFormula ElimIff(BoolFormula f) => f switch
    {
        BoolIff(var l, var r) => new BoolAnd(
            new BoolImp(ElimIff(l), ElimIff(r)),
            new BoolImp(ElimIff(r), ElimIff(l))),
        BoolNot(var x) => new BoolNot(ElimIff(x)),
        BoolAnd(var l, var r) => new BoolAnd(ElimIff(l), ElimIff(r)),
        BoolOr(var l, var r) => new BoolOr(ElimIff(l), ElimIff(r)),
        BoolImp(var l, var r) => new BoolImp(ElimIff(l), ElimIff(r)),
        _ => f,
    };

    private static BoolFormula ElimImp(BoolFormula f) => f switch
    {
        BoolImp(var l, var r) => new BoolOr(new BoolNot(ElimImp(l)), ElimImp(r)),
        BoolNot(var x) => new BoolNot(ElimImp(x)),
        BoolAnd(var l, var r) => new BoolAnd(ElimImp(l), ElimImp(r)),
        BoolOr(var l, var r) => new BoolOr(ElimImp(l), ElimImp(r)),
        _ => f,
    };

    private static BoolFormula PushNot(BoolFormula f, bool negate) => f switch
    {
        BoolVar v => negate ? new BoolNot(v) : v,
        BoolNot(var x) => PushNot(x, !negate),
        BoolAnd(var l, var r) => negate
            ? new BoolOr(PushNot(l, true), PushNot(r, true))
            : new BoolAnd(PushNot(l, false), PushNot(r, false)),
        BoolOr(var l, var r) => negate
            ? new BoolAnd(PushNot(l, true), PushNot(r, true))
            : new BoolOr(PushNot(l, false), PushNot(r, false)),
        _ => throw new ArgumentException($"Unsupported node {f.GetType().Name}"),
    };

    private static List<List<CnfLiteral>> Distribute(BoolFormula f)
    {
        switch (f)
        {
            case BoolVar v:
                return new List<List<CnfLiteral>> { new() { new CnfLiteral(v.Name, false) } };
            case BoolNot(BoolVar v):
                return new List<List<CnfLiteral>> { new() { new CnfLiteral(v.Name, true) } };
            case BoolAnd(var l, var r):
            {
                var a = Distribute(l);
                var b = Distribute(r);
                a.AddRange(b);
                return a;
            }
            case BoolOr(var l, var r):
            {
                var a = Distribute(l);
                var b = Distribute(r);
                var result = new List<List<CnfLiteral>>();
                foreach (var ca in a)
                    foreach (var cb in b)
                    {
                        var merged = new List<CnfLiteral>(ca);
                        merged.AddRange(cb);
                        result.Add(merged);
                    }
                return result;
            }
            default:
                throw new ArgumentException($"Non-NNF node {f.GetType().Name}");
        }
    }
}

public abstract record BoolFormula;
public sealed record BoolVar(string Name) : BoolFormula
{
    public string Name { get; init; } = !string.IsNullOrWhiteSpace(Name)
        ? Name
        : throw new ArgumentException("Variable name must be non-blank.", nameof(Name));
}
public sealed record BoolNot(BoolFormula Inner) : BoolFormula;
public sealed record BoolAnd(BoolFormula Left, BoolFormula Right) : BoolFormula;
public sealed record BoolOr(BoolFormula Left, BoolFormula Right) : BoolFormula;
public sealed record BoolImp(BoolFormula Left, BoolFormula Right) : BoolFormula;
public sealed record BoolIff(BoolFormula Left, BoolFormula Right) : BoolFormula;

public sealed record CnfLiteral(string Variable, bool Negated)
{
    public string Variable { get; init; } = !string.IsNullOrWhiteSpace(Variable)
        ? Variable
        : throw new ArgumentException("Variable must be non-blank.", nameof(Variable));
}

public sealed record CnfReport(
    IReadOnlyList<IReadOnlyList<CnfLiteral>> Clauses,
    int ClauseCount,
    string Reason);
