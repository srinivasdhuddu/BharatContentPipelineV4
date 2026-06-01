// Bharat Cinema OS · Stage-1 Development · E0.5.S5 — Aggregator inputs.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// Non-axis context the aggregator needs to compute the final
/// verdict + cache key. Seed and ModelVersionWeightsHash satisfy
/// CIL #2; PrivacyFrozen satisfies CIL #4.
/// </summary>
public sealed record SelfCertAggregateInputs(
    string Seed,
    string ModelVersionWeightsHash,
    bool PrivacyFrozen,
    int RegenAttempts,
    int MaxRegenAttempts,
    ImmutableArray<string> RegenEligibleAxes);
