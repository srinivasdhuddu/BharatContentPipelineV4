// Bharat Cinema OS · P-CLEAN S5 — Universal Format Budget seam.
//
// Replaces legacy shot-tier budget matrix lookups in product code. Budgets
// (target duration, tolerance, max cost) are now keyed on the 9-dial
// (FormatOrdinal + DurationOrdinal), not on hard-coded enum tiers.
//
// Default DI binding: `NullFormatBudget` (returns null = no policy).
//
// Ns: cinema.budget.format

namespace SharedLibrary.Intelligence.Roster.V1;

public sealed record FormatBudget(
    double TargetDurationSec,
    double ToleranceSec,
    decimal MaxCostUsd,
    System.Collections.Generic.IReadOnlyDictionary<string, string> OpaqueLimits);

public interface IFormatBudget
{
    FormatBudget? TryGet(int formatOrdinal, int durationOrdinal);
}

public sealed class NullFormatBudget : IFormatBudget
{
    public FormatBudget? TryGet(int formatOrdinal, int durationOrdinal) => null;
}
