// ============================================================================
// SLAReporter — Innovation 5.9ae
// ============================================================================
// 53RD FUSION. The SLA-REPORTING axis. Given total uptime minutes, total
// downtime minutes, and the SLA target uptime ratio in [0..1], compute
// actual uptime ratio, breach (= actual < target), error budget
// (1-target) * total, error budget consumed (downtime), and burn rate
// = consumed / budget (clamped at infinity-guard via total>0 check).
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record SLAWindow(int UptimeMinutes, int DowntimeMinutes, double TargetUptime)
{
    public int UptimeMinutes { get; init; } = UptimeMinutes >= 0
        ? UptimeMinutes : throw new ArgumentOutOfRangeException(nameof(UptimeMinutes));

    public int DowntimeMinutes { get; init; } = DowntimeMinutes >= 0
        ? DowntimeMinutes : throw new ArgumentOutOfRangeException(nameof(DowntimeMinutes));

    public double TargetUptime { get; init; } = TargetUptime is >= 0 and <= 1
        ? TargetUptime : throw new ArgumentOutOfRangeException(nameof(TargetUptime));
}

public sealed record SLAReport(
    int TotalMinutes,
    int UptimeMinutes,
    int DowntimeMinutes,
    double TargetUptime,
    double ActualUptime,
    double ErrorBudgetMinutes,
    double ErrorBudgetConsumed,
    double BurnRate,
    bool Breached,
    string Reason);

public static class SLAReporter
{
    private const string Ns = "VL.cog.sla";

    public static SLAReport Report(SLAWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);

        int total = window.UptimeMinutes + window.DowntimeMinutes;
        double actual = total == 0 ? 1.0 : (double)window.UptimeMinutes / total;
        double budget = (1.0 - window.TargetUptime) * total;
        double consumed = window.DowntimeMinutes;
        double burn = budget <= 0 ? (consumed > 0 ? double.PositiveInfinity : 0.0) : consumed / budget;
        bool breached = actual < window.TargetUptime;

        return new SLAReport(
            TotalMinutes: total,
            UptimeMinutes: window.UptimeMinutes,
            DowntimeMinutes: window.DowntimeMinutes,
            TargetUptime: window.TargetUptime,
            ActualUptime: actual,
            ErrorBudgetMinutes: budget,
            ErrorBudgetConsumed: consumed,
            BurnRate: burn,
            Breached: breached,
            Reason: $"{Ns}: total={total}m, actual={actual:0.000}, target={window.TargetUptime:0.000}, burn={burn:0.000}, breached={breached}.");
    }
}
