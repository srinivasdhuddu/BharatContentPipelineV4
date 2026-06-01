// ============================================================================
// CoherenceReportMerger — Innovation 5.9e
// ============================================================================
// TWENTY-SEVENTH FUSION. The DISTRIBUTED axis - first lab primitive that
// reasons across MULTIPLE lab nodes. Folds per-node CoherenceReport rows
// into a single cluster-wide view, surfacing agreement metrics. Two nodes
// that both report Critical agree (high severity, high agreement); a split
// where some nodes are Ok and others Critical surfaces as low agreement.
//
// Pure: no clock, no I/O, no DI. Deterministic. Stateless.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One node's coherence audit, tagged with the node id.</summary>
public sealed record NodeCoherenceReport(string NodeId, CoherenceReport Report);

public sealed record CoherenceMergeReport(
    int NodeCount,
    int OkNodeCount,
    int WarnNodeCount,
    int CriticalNodeCount,
    CoherenceSeverity ConsensusSeverity,
    double AgreementRate,            // dominantNodeCount / NodeCount, 0 when NodeCount=0
    int TotalFindings,
    string Reason);

public static class CoherenceReportMerger
{
    private const string Ns = "VL.cog.consensus";

    public static CoherenceMergeReport Merge(IReadOnlyList<NodeCoherenceReport> nodeReports)
    {
        if (nodeReports is null) throw new ArgumentNullException(nameof(nodeReports));

        if (nodeReports.Count == 0)
        {
            return new CoherenceMergeReport(
                NodeCount: 0, OkNodeCount: 0, WarnNodeCount: 0, CriticalNodeCount: 0,
                ConsensusSeverity: CoherenceSeverity.Ok,
                AgreementRate: 0.0, TotalFindings: 0,
                Reason: $"{Ns} empty");
        }

        int ok = 0, warn = 0, crit = 0, totalFindings = 0;
        foreach (var nr in nodeReports)
        {
            if (nr is null || nr.Report is null)
                throw new ArgumentNullException(nameof(nodeReports), "node report cannot be null");
            switch (nr.Report.OverallSeverity)
            {
                case CoherenceSeverity.Ok:       ok++; break;
                case CoherenceSeverity.Warn:     warn++; break;
                case CoherenceSeverity.Critical: crit++; break;
            }
            totalFindings += nr.Report.Findings.Count;
        }

        // Consensus = majority severity; ties broken by max severity (Critical > Warn > Ok).
        int max = Math.Max(ok, Math.Max(warn, crit));
        CoherenceSeverity consensus =
            crit == max ? CoherenceSeverity.Critical :
            warn == max ? CoherenceSeverity.Warn :
                          CoherenceSeverity.Ok;

        double agreement = (double)max / nodeReports.Count;

        return new CoherenceMergeReport(
            NodeCount:         nodeReports.Count,
            OkNodeCount:       ok,
            WarnNodeCount:     warn,
            CriticalNodeCount: crit,
            ConsensusSeverity: consensus,
            AgreementRate:     agreement,
            TotalFindings:     totalFindings,
            Reason:            $"{Ns} nodes={nodeReports.Count} consensus={consensus} agreement={agreement:F2}");
    }
}
