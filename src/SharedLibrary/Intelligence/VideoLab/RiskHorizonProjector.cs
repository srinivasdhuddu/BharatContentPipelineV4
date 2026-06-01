// ============================================================================
// RiskHorizonProjector — Innovation 5.9aj
// ============================================================================
// 58TH FUSION. The RISK-HORIZON axis. Given a per-day failure
// probability p ∈ [0..1] and a horizon H days, project the cumulative
// risk across the horizon assuming independent days:
//   cumulativeRisk = 1 - (1 - p)^H
// Also reports the day index at which cumulative risk first meets a
// caller-supplied alert threshold (or -1 if it never does within H).
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record RiskHorizonInput(double DailyFailureProbability, int HorizonDays, double AlertThreshold = 0.5)
{
    public double DailyFailureProbability { get; init; } = DailyFailureProbability is >= 0 and <= 1
        ? DailyFailureProbability : throw new ArgumentOutOfRangeException(nameof(DailyFailureProbability));

    public int HorizonDays { get; init; } = HorizonDays >= 1
        ? HorizonDays : throw new ArgumentOutOfRangeException(nameof(HorizonDays));

    public double AlertThreshold { get; init; } = AlertThreshold is >= 0 and <= 1
        ? AlertThreshold : throw new ArgumentOutOfRangeException(nameof(AlertThreshold));
}

public sealed record RiskHorizonReport(
    double DailyFailureProbability,
    int HorizonDays,
    double AlertThreshold,
    double CumulativeRisk,
    int AlertDay,
    bool CrossesThreshold,
    string Reason);

public static class RiskHorizonProjector
{
    private const string Ns = "VL.cog.risk";

    public static RiskHorizonReport Project(RiskHorizonInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        double survival = 1.0 - input.DailyFailureProbability;
        double cumulative = 1.0 - Math.Pow(survival, input.HorizonDays);

        int alertDay = -1;
        bool crosses = false;
        if (input.DailyFailureProbability == 0)
        {
            // never crosses unless threshold is 0
            if (input.AlertThreshold == 0)
            {
                alertDay = 1;
                crosses = true;
            }
        }
        else
        {
            double cum = 0;
            for (int d = 1; d <= input.HorizonDays; d++)
            {
                cum = 1.0 - Math.Pow(survival, d);
                if (cum >= input.AlertThreshold)
                {
                    alertDay = d;
                    crosses = true;
                    break;
                }
            }
        }

        return new RiskHorizonReport(
            DailyFailureProbability: input.DailyFailureProbability,
            HorizonDays: input.HorizonDays,
            AlertThreshold: input.AlertThreshold,
            CumulativeRisk: cumulative,
            AlertDay: alertDay,
            CrossesThreshold: crosses,
            Reason: $"{Ns}: p={input.DailyFailureProbability:0.000}, h={input.HorizonDays}d; cumRisk={cumulative:0.000}, alertDay={alertDay}, crosses={crosses}.");
    }
}
