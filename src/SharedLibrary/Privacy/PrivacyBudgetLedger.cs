using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Services;

namespace SharedLibrary.Privacy;

/// <summary>
/// INNOVATION-LOCK Phase 3.1 — Privacy budget ledger.
///
/// Every analytics surface (insights, trending niches, watch-time
/// heatmaps) MUST go through this ledger. The ledger:
///   1) tracks total epsilon + delta spent against a fixed (eps_max,
///      delta_max) budget per analytics scope;
///   2) selects the tighter regime between basic and advanced
///      composition via PrivacyComposition.Compose;
///   3) FREEZES the scope when the budget is exhausted: subsequent
///      Charge() calls return a frozen result and emit a frozen reason
///      so the UI can render a budget-exhausted lock state;
///   4) emits VL.cog.privacy.* reasons on every operation.
///
/// Determinism contract: pure in-memory state machine; given the same
/// sequence of charges, the ledger ends in the same state.
/// </summary>
public sealed class PrivacyBudgetLedger : IPrivacyBudgetLedger
{
    private const string Ns = "VL.cog.privacy.ledger";

    private readonly object _lock = new();
    private readonly Dictionary<string, ScopeState> _scopes = new(StringComparer.Ordinal);
    private readonly double _deltaPrime;

    public PrivacyBudgetLedger(double deltaPrime = 1e-6)
    {
        if (deltaPrime <= 0 || deltaPrime >= 1)
            throw new ArgumentOutOfRangeException(nameof(deltaPrime));
        _deltaPrime = deltaPrime;
    }

    public void RegisterScope(string scopeId, double epsilonMax, double deltaMax)
    {
        if (string.IsNullOrWhiteSpace(scopeId)) throw new ArgumentException("scopeId required.", nameof(scopeId));
        if (!double.IsFinite(epsilonMax) || epsilonMax <= 0) throw new ArgumentOutOfRangeException(nameof(epsilonMax));
        if (!double.IsFinite(deltaMax) || deltaMax <= 0 || deltaMax >= 1) throw new ArgumentOutOfRangeException(nameof(deltaMax));
        lock (_lock)
        {
            _scopes[scopeId] = new ScopeState(scopeId, epsilonMax, deltaMax);
        }
    }

    public PrivacyChargeResult Charge(string scopeId, double epsilon, double delta)
    {
        if (string.IsNullOrWhiteSpace(scopeId)) throw new ArgumentException("scopeId required.", nameof(scopeId));
        if (!double.IsFinite(epsilon) || epsilon <= 0) throw new ArgumentOutOfRangeException(nameof(epsilon));
        if (!double.IsFinite(delta) || delta < 0 || delta >= 1) throw new ArgumentOutOfRangeException(nameof(delta));

        lock (_lock)
        {
            if (!_scopes.TryGetValue(scopeId, out var s))
                throw new InvalidOperationException($"Unknown privacy scope '{scopeId}'. Call RegisterScope first.");

            if (s.Frozen)
            {
                return new PrivacyChargeResult(
                    Granted: false, Frozen: true,
                    EpsilonSpent: s.EpsilonSpent, DeltaSpent: s.DeltaSpent,
                    EpsilonMax: s.EpsilonMax, DeltaMax: s.DeltaMax,
                    Regime: s.LastRegime,
                    Reason: $"{Ns} scope={scopeId} state=frozen denied eps={epsilon} delta={delta}");
            }

            int kAfter = s.ChargeCount + 1;
            // Use uniform-eps composition: assume each charge is at most current epsilon.
            // We track the MAX per-charge eps so composition stays valid for heterogeneous
            // charges (sum-of-max approximation; conservative).
            double epsForComposition = Math.Max(s.MaxPerChargeEpsilon, epsilon);
            double deltaForComposition = Math.Max(s.MaxPerChargeDelta, delta);

            CompositionResult comp;
            try
            {
                comp = PrivacyComposition.Compose(epsForComposition, deltaForComposition, kAfter, _deltaPrime);
            }
            catch (ArgumentOutOfRangeException)
            {
                // delta=0 input -> Compose rejects; fall back to basic-only.
                comp = new CompositionResult(kAfter * epsForComposition, kAfter * deltaForComposition, "basic-fallback",
                    $"{Ns} fallback");
            }

            bool fits = comp.TotalEpsilon <= s.EpsilonMax && comp.TotalDelta <= s.DeltaMax;
            if (!fits)
            {
                s.Frozen = true;
                s.LastRegime = comp.Regime;
                return new PrivacyChargeResult(
                    Granted: false, Frozen: true,
                    EpsilonSpent: s.EpsilonSpent, DeltaSpent: s.DeltaSpent,
                    EpsilonMax: s.EpsilonMax, DeltaMax: s.DeltaMax,
                    Regime: comp.Regime,
                    Reason: $"{Ns} scope={scopeId} budget-exhausted; freezing. proj_eps={comp.TotalEpsilon.ToString("F4", CultureInfo.InvariantCulture)} eps_max={s.EpsilonMax}");
            }

            s.ChargeCount = kAfter;
            s.MaxPerChargeEpsilon = epsForComposition;
            s.MaxPerChargeDelta = deltaForComposition;
            s.EpsilonSpent = comp.TotalEpsilon;
            s.DeltaSpent = comp.TotalDelta;
            s.LastRegime = comp.Regime;

            return new PrivacyChargeResult(
                Granted: true, Frozen: false,
                EpsilonSpent: s.EpsilonSpent, DeltaSpent: s.DeltaSpent,
                EpsilonMax: s.EpsilonMax, DeltaMax: s.DeltaMax,
                Regime: comp.Regime,
                Reason: $"{Ns} scope={scopeId} k={kAfter} regime={comp.Regime} eps_spent={s.EpsilonSpent.ToString("F4", CultureInfo.InvariantCulture)}");
        }
    }

    public PrivacyScopeSnapshot Snapshot(string scopeId)
    {
        lock (_lock)
        {
            if (!_scopes.TryGetValue(scopeId, out var s))
                throw new InvalidOperationException($"Unknown privacy scope '{scopeId}'.");
            return new PrivacyScopeSnapshot(
                ScopeId: s.ScopeId,
                EpsilonMax: s.EpsilonMax, DeltaMax: s.DeltaMax,
                EpsilonSpent: s.EpsilonSpent, DeltaSpent: s.DeltaSpent,
                ChargeCount: s.ChargeCount,
                Frozen: s.Frozen,
                Regime: s.LastRegime);
        }
    }

    public IReadOnlyList<PrivacyScopeSnapshot> SnapshotAll()
    {
        lock (_lock)
        {
            var list = new List<PrivacyScopeSnapshot>(_scopes.Count);
            foreach (var s in _scopes.Values)
            {
                list.Add(new PrivacyScopeSnapshot(
                    s.ScopeId, s.EpsilonMax, s.DeltaMax,
                    s.EpsilonSpent, s.DeltaSpent, s.ChargeCount, s.Frozen, s.LastRegime));
            }
            list.Sort((a, b) => string.CompareOrdinal(a.ScopeId, b.ScopeId));
            return list;
        }
    }

    private sealed class ScopeState
    {
        public string ScopeId { get; }
        public double EpsilonMax { get; }
        public double DeltaMax { get; }
        public double EpsilonSpent { get; set; }
        public double DeltaSpent { get; set; }
        public double MaxPerChargeEpsilon { get; set; }
        public double MaxPerChargeDelta { get; set; }
        public int ChargeCount { get; set; }
        public bool Frozen { get; set; }
        public string LastRegime { get; set; } = "none";

        public ScopeState(string id, double epsMax, double delMax)
        { ScopeId = id; EpsilonMax = epsMax; DeltaMax = delMax; }
    }
}

public interface IPrivacyBudgetLedger
{
    void RegisterScope(string scopeId, double epsilonMax, double deltaMax);
    PrivacyChargeResult Charge(string scopeId, double epsilon, double delta);
    PrivacyScopeSnapshot Snapshot(string scopeId);
    IReadOnlyList<PrivacyScopeSnapshot> SnapshotAll();
}

public sealed record PrivacyChargeResult(
    bool Granted,
    bool Frozen,
    double EpsilonSpent,
    double DeltaSpent,
    double EpsilonMax,
    double DeltaMax,
    string Regime,
    string Reason);

public sealed record PrivacyScopeSnapshot(
    string ScopeId,
    double EpsilonMax,
    double DeltaMax,
    double EpsilonSpent,
    double DeltaSpent,
    int ChargeCount,
    bool Frozen,
    string Regime);
