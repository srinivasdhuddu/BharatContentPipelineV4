// ============================================================================
// DerivationVerifier — Innovation 5.9br
// ============================================================================
// 92ND FUSION. The DERIVATION axis. Given a sequence of derivation
// steps (StepName, ExpectedHash, ActualHash), project a verification
// report flagging discrepancies and the first break point.
//
//   match[i] = expected[i] == actual[i]   (StringComparer.Ordinal)
//   First mismatch in step order is the break point; subsequent steps
//   are flagged Tainted (continuation may be derived from a corrupt
//   upstream).
//
// Reports per-step rows (StepName, Expected, Actual, Match, Tainted),
// plus counts and break-point name.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record DerivationStep(string StepName, string ExpectedHash, string ActualHash)
{
    public string StepName { get; } = Validate(StepName, nameof(StepName));
    public string ExpectedHash { get; } = Validate(ExpectedHash, nameof(ExpectedHash));
    public string ActualHash { get; } = Validate(ActualHash, nameof(ActualHash));

    private static string Validate(string v, string name) =>
        string.IsNullOrWhiteSpace(v) ? throw new ArgumentException($"{name} required.", name) : v;
}

public sealed record DerivationRow(string StepName, string Expected, string Actual, bool Match, bool Tainted);

public sealed record DerivationReport(
    int StepCount,
    int MatchCount,
    int MismatchCount,
    int TaintedCount,
    string? FirstBreak,
    bool ChainIntact,
    IReadOnlyList<DerivationRow> Rows,
    string Reason);

public static class DerivationVerifier
{
    private const string Ns = "VL.cog.derivation";

    public static DerivationReport Verify(IEnumerable<DerivationStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var arr = steps.ToArray();

        if (arr.Length == 0)
        {
            return new DerivationReport(0, 0, 0, 0, null, true, Array.Empty<DerivationRow>(),
                $"{Ns}: no steps; chain trivially intact.");
        }

        var rows = new List<DerivationRow>(arr.Length);
        string? firstBreak = null;
        bool tainted = false;
        foreach (var s in arr)
        {
            bool match = StringComparer.Ordinal.Equals(s.ExpectedHash, s.ActualHash);
            if (!match && firstBreak is null) firstBreak = s.StepName;
            if (firstBreak is not null && !object.ReferenceEquals(s.StepName, firstBreak))
            {
                // mark steps after the first break as tainted (the break itself is mismatched, not tainted)
            }
            bool isTainted = tainted; // tainted if a prior break occurred
            rows.Add(new DerivationRow(s.StepName, s.ExpectedHash, s.ActualHash, match, isTainted));
            if (!match) tainted = true;
        }

        int matchCount = rows.Count(r => r.Match);
        int mismatchCount = rows.Count - matchCount;
        int taintedCount = rows.Count(r => r.Tainted);
        bool intact = mismatchCount == 0;

        string reason = intact
            ? $"{Ns}: chain intact across {arr.Length} step(s)."
            : $"{Ns}: {mismatchCount} mismatch(es) over {arr.Length} step(s); first break at '{firstBreak}', {taintedCount} tainted downstream.";

        return new DerivationReport(arr.Length, matchCount, mismatchCount, taintedCount, firstBreak, intact, rows, reason);
    }
}
