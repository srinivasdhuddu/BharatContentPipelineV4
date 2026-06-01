using System;
using SharedLibrary.Privacy;

namespace SharedLibrary.Cognitive;

/// <summary>
/// COGNITIVE-LOCK Phase 12.1 — wires <see cref="IPrivacyGate"/> to the
/// existing <see cref="PrivacyBudgetLedger"/>. Every CIL inference path
/// charges a fixed (epsilon, delta) on the supplied scope; on
/// exhaustion the gate denies and CILBus emits a Frozen prediction.
/// </summary>
public sealed class LedgerPrivacyGate : IPrivacyGate
{
    private const string Ns = "VL.cog.cil.privacy";
    private readonly IPrivacyBudgetLedger _ledger;
    private readonly double _epsilonPerCall;
    private readonly double _deltaPerCall;

    public LedgerPrivacyGate(
        IPrivacyBudgetLedger ledger,
        double epsilonPerCall = 0.10,
        double deltaPerCall = 1e-7)
    {
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        if (!double.IsFinite(epsilonPerCall) || epsilonPerCall <= 0)
            throw new ArgumentOutOfRangeException(nameof(epsilonPerCall));
        if (!double.IsFinite(deltaPerCall) || deltaPerCall <= 0 || deltaPerCall >= 1)
            throw new ArgumentOutOfRangeException(nameof(deltaPerCall));
        _epsilonPerCall = epsilonPerCall;
        _deltaPerCall = deltaPerCall;
    }

    public bool Allow(string scope, out string reason)
    {
        if (string.IsNullOrWhiteSpace(scope))
        {
            reason = $"{Ns} deny scope=<empty>";
            return false;
        }

        PrivacyChargeResult result;
        try
        {
            result = _ledger.Charge(scope, _epsilonPerCall, _deltaPerCall);
        }
        catch (InvalidOperationException ex)
        {
            // Unknown scope: deny rather than throw upward so the bus
            // emits a Frozen prediction instead of crashing the call.
            reason = $"{Ns} deny scope={scope} cause={ex.Message}";
            return false;
        }

        if (result.Granted)
        {
            reason = $"{Ns} allow scope={scope} eps_spent={result.EpsilonSpent:F4} regime={result.Regime}";
            return true;
        }

        reason = $"{Ns} frozen scope={scope} {result.Reason}";
        return false;
    }
}
