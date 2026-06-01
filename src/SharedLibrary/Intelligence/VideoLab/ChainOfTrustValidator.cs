// ============================================================================
// ChainOfTrustValidator — Innovation 5.9bt
// ============================================================================
// 94TH FUSION. The CHAIN-OF-TRUST axis. Given an ordered sequence of
// signed steps (StepName, PrevSignature, Signature, Signed) where each
// step's PrevSignature must equal the previous step's Signature for the
// chain to be continuous and Signed must be true for the link to be
// valid, project a continuity report:
//
//   - first step requires PrevSignature == "GENESIS" sentinel.
//   - break point: first step whose link is invalid (PrevSignature
//     mismatch or Signed=false).
//   - tainted steps: all steps after the first break.
//
// Reports per-step row (StepName, LinkValid, Tainted), plus
// FirstBreak and TrustIntact flag.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record TrustStep(string StepName, string PrevSignature, string Signature, bool Signed)
{
    public const string Genesis = "GENESIS";

    public string StepName { get; } = Validate(StepName, nameof(StepName));
    public string PrevSignature { get; } = Validate(PrevSignature, nameof(PrevSignature));
    public string Signature { get; } = Validate(Signature, nameof(Signature));

    private static string Validate(string v, string name) =>
        string.IsNullOrWhiteSpace(v) ? throw new ArgumentException($"{name} required.", name) : v;
}

public sealed record TrustRow(string StepName, bool LinkValid, bool Tainted, string Reason);

public sealed record TrustReport(
    int StepCount,
    int ValidCount,
    int InvalidCount,
    int TaintedCount,
    string? FirstBreak,
    bool TrustIntact,
    IReadOnlyList<TrustRow> Rows,
    string Reason);

public static class ChainOfTrustValidator
{
    private const string Ns = "VL.cog.chainoftrust";

    public static TrustReport Validate(IEnumerable<TrustStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var arr = steps.ToArray();

        if (arr.Length == 0)
        {
            return new TrustReport(0, 0, 0, 0, null, true, Array.Empty<TrustRow>(),
                $"{Ns}: no steps; trust trivially intact.");
        }

        var rows = new List<TrustRow>(arr.Length);
        string? firstBreak = null;
        bool tainted = false;
        string previousSignature = TrustStep.Genesis;

        foreach (var s in arr)
        {
            bool linkOk = StringComparer.Ordinal.Equals(s.PrevSignature, previousSignature) && s.Signed;
            string why;
            if (!StringComparer.Ordinal.Equals(s.PrevSignature, previousSignature))
                why = $"prev-signature mismatch (expected '{previousSignature}', got '{s.PrevSignature}')";
            else if (!s.Signed)
                why = "step not signed";
            else
                why = "ok";

            if (!linkOk && firstBreak is null) firstBreak = s.StepName;
            rows.Add(new TrustRow(s.StepName, linkOk, tainted, why));
            if (!linkOk) tainted = true;
            previousSignature = s.Signature;
        }

        int validCount = rows.Count(r => r.LinkValid);
        int invalidCount = rows.Count - validCount;
        int taintedCount = rows.Count(r => r.Tainted);
        bool intact = invalidCount == 0;

        string reason = intact
            ? $"{Ns}: chain of trust intact across {arr.Length} step(s)."
            : $"{Ns}: {invalidCount} invalid link(s) over {arr.Length} step(s); first break at '{firstBreak}', {taintedCount} tainted downstream.";

        return new TrustReport(arr.Length, validCount, invalidCount, taintedCount, firstBreak, intact, rows, reason);
    }
}
