// Bharat Cinema OS · Tier 4.10 · PrivacyBudget integration v1 (additive
// on top of existing SharedLibrary/Privacy/PrivacyBudgetLedger which
// is left intact per Law 15).
//
// Purpose:
//   1. Signed PrivacyBudgetRecord per scope (e.g. character × nativity).
//   2. Pure-static debit service — frozen axis refuses further charges.
//   3. ComposeCacheKeyExtension: mixes budget hash + axis spent vector
//      into a deterministic 64-hex extension downstream caches MUST
//      append to their replayable-cache key so frozen-scope hits don't
//      mask budget exhaustion.
//
// Charter Ns:
//   cinema.privacy.budget.record
//   cinema.privacy.budget.service

namespace SharedLibrary.Intelligence.PrivacyBudget.V1;

public enum PrivacyAxisId
{
    Text         = 1,
    Voice        = 2,
    Face         = 3,
    Performance  = 4,
    Memory       = 5,
}

public sealed record PrivacyBudgetRecord(
    string                                                                              Schema,
    string                                                                              ScopeId,
    System.Collections.Generic.IReadOnlyDictionary<PrivacyAxisId, double>               EpsilonByAxis,
    System.Collections.Generic.IReadOnlyDictionary<PrivacyAxisId, double>               SpentByAxis,
    string                                                                              EpsilonHashBlake2bHex,
    string                                                                              BudgetHashBlake2bHex,
    string                                                                              SignatureHex)
{
    public const string SchemaTag        = "cinema.privacy.budget.record.v1";
    public const double EpsilonMin       = 0.0;
    public const double EpsilonMax       = 100.0;
    public const int    AxisCardinality  = 5;
}
