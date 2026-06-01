// Bharat Cinema OS · Stage-1 Development · E0.5.S5 — Aggregator result.

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// Aggregator output. <see cref="RegenAxis"/> is non-null only when
/// <see cref="FinalVerdict"/> == <see cref="SelfCertAxis.AggregateRegenAxis"/>.
/// </summary>
public sealed record SelfCertAggregateResult(
    string FinalVerdict,
    string? RegenAxis,
    string CacheKeyHex,
    string Reason);
