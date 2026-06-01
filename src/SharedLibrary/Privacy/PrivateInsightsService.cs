using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Privacy;

/// <summary>
/// INNOVATION-LOCK Phase 3.2 — privacy-native insights service.
///
/// Wraps PrivacyBudgetLedger + GaussianMechanism so analytics surfaces
/// (e.g. "how many viewers watched topic X this week") are released
/// only when the per-scope (eps, delta) budget can absorb the charge.
/// When the budget is exhausted the scope is frozen and the surface
/// returns a frozen response (no number leaked) with a UI-renderable
/// reason. This is what DoD #5 demands: every insight emits an (eps,
/// delta) bound; budget meter live; budget-exhausted state freezes
/// queries.
/// </summary>
public sealed class PrivateInsightsService
{
    private const string Ns = "VL.cog.privacy.insight";
    private readonly IPrivacyBudgetLedger _ledger;

    public PrivateInsightsService(IPrivacyBudgetLedger ledger)
    {
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
    }

    /// <summary>
    /// Release a single real-valued count/aggregate under the Gaussian
    /// mechanism with the supplied per-query (eps, delta).
    /// </summary>
    public PrivateInsightResult ReleaseCount(
        string scopeId,
        string insightLabel,
        double trueValue,
        double l2Sensitivity,
        double epsilon,
        double delta,
        int seed)
    {
        if (string.IsNullOrWhiteSpace(scopeId)) throw new ArgumentException("scopeId required.", nameof(scopeId));
        if (string.IsNullOrWhiteSpace(insightLabel)) throw new ArgumentException("insightLabel required.", nameof(insightLabel));

        var charge = _ledger.Charge(scopeId, epsilon, delta);
        if (!charge.Granted)
        {
            return new PrivateInsightResult(
                Released: false, NoisyValue: double.NaN, Sigma: double.NaN,
                Epsilon: epsilon, Delta: delta,
                ScopeSnapshot: _ledger.Snapshot(scopeId),
                Reason: $"{Ns} scope={scopeId} insight={insightLabel} status=frozen reason={charge.Reason}");
        }

        var release = GaussianMechanism.Release(trueValue, l2Sensitivity, epsilon, delta, seed);
        return new PrivateInsightResult(
            Released: true, NoisyValue: release.NoisyAnswer, Sigma: release.Sigma,
            Epsilon: epsilon, Delta: delta,
            ScopeSnapshot: _ledger.Snapshot(scopeId),
            Reason: $"{Ns} scope={scopeId} insight={insightLabel} sigma={release.Sigma:F4} eps_spent={charge.EpsilonSpent:F4}");
    }

    /// <summary>
    /// Bulk-release a vector of insights against the same scope.
    /// </summary>
    public IReadOnlyList<PrivateInsightResult> ReleaseBatch(
        string scopeId,
        IReadOnlyList<(string label, double trueValue)> insights,
        double l2Sensitivity,
        double epsilonPer,
        double deltaPer,
        int seed)
    {
        if (insights is null) throw new ArgumentNullException(nameof(insights));
        var results = new List<PrivateInsightResult>(insights.Count);
        for (int i = 0; i < insights.Count; i++)
        {
            results.Add(ReleaseCount(scopeId, insights[i].label, insights[i].trueValue,
                l2Sensitivity, epsilonPer, deltaPer, seed + i));
        }
        return results;
    }
}

public sealed record PrivateInsightResult(
    bool Released,
    double NoisyValue,
    double Sigma,
    double Epsilon,
    double Delta,
    PrivacyScopeSnapshot ScopeSnapshot,
    string Reason);
