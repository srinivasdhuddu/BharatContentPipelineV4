// ============================================================================
// PolicyComplianceAuditor — Innovation 5.9ak
// ============================================================================
// 59TH FUSION. The POLICY-COMPLIANCE axis. Given a list of named
// metric assertions — each metric has an actual value and an
// inclusive [Min, Max] range — flag violations and produce a
// compliance ratio = compliantCount / total. Range with Min>Max is
// rejected at construction.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record PolicyAssertion(string MetricName, double ActualValue, double MinAllowed, double MaxAllowed)
{
    public double MinAllowed { get; init; } = !double.IsNaN(MinAllowed)
        ? MinAllowed : throw new ArgumentOutOfRangeException(nameof(MinAllowed));

    public double MaxAllowed { get; init; } = !double.IsNaN(MaxAllowed) && MaxAllowed >= MinAllowed
        ? MaxAllowed : throw new ArgumentOutOfRangeException(nameof(MaxAllowed));

    public double ActualValue { get; init; } = !double.IsNaN(ActualValue)
        ? ActualValue : throw new ArgumentOutOfRangeException(nameof(ActualValue));
}

public sealed record ComplianceRow(
    string MetricName,
    double ActualValue,
    double MinAllowed,
    double MaxAllowed,
    bool Compliant,
    double Deviation);

public sealed record PolicyComplianceReport(
    IReadOnlyList<ComplianceRow> Rows,
    int TotalCount,
    int CompliantCount,
    int ViolationCount,
    double ComplianceRatio,
    string Reason);

public static class PolicyComplianceAuditor
{
    private const string Ns = "VL.cog.policy";

    public static PolicyComplianceReport Audit(IReadOnlyList<PolicyAssertion> assertions)
    {
        ArgumentNullException.ThrowIfNull(assertions);

        var rows = new List<ComplianceRow>(assertions.Count);
        int compliant = 0;
        foreach (var a in assertions)
        {
            if (a is null) throw new ArgumentException("Assertion is null.", nameof(assertions));
            bool ok = a.ActualValue >= a.MinAllowed && a.ActualValue <= a.MaxAllowed;
            double dev =
                a.ActualValue < a.MinAllowed ? a.MinAllowed - a.ActualValue :
                a.ActualValue > a.MaxAllowed ? a.ActualValue - a.MaxAllowed :
                0.0;
            rows.Add(new ComplianceRow(a.MetricName ?? string.Empty, a.ActualValue, a.MinAllowed, a.MaxAllowed, ok, dev));
            if (ok) compliant++;
        }

        var ordered = rows
            .OrderBy(r => r.Compliant) // violations first
            .ThenByDescending(r => r.Deviation)
            .ThenBy(r => r.MetricName, StringComparer.Ordinal)
            .ToArray();

        double ratio = assertions.Count == 0 ? 1.0 : (double)compliant / assertions.Count;

        return new PolicyComplianceReport(
            Rows: ordered,
            TotalCount: assertions.Count,
            CompliantCount: compliant,
            ViolationCount: assertions.Count - compliant,
            ComplianceRatio: ratio,
            Reason: $"{Ns}: {compliant}/{assertions.Count} compliant; ratio={ratio:0.000}.");
    }
}
