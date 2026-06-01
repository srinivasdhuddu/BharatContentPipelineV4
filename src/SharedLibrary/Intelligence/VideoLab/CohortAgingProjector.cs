// ============================================================================
// CohortAgingProjector — Innovation 5.9bu
// ============================================================================
// 95TH FUSION. The COHORT-AGING axis. Given a list of entities each
// with an integer age (days/steps since onboarding) and an active flag,
// bucket by age band and project active vs dormant counts per band:
//
//   Bands (closed-open): [0,7), [7,30), [30,90), [90,365), [365,inf)
//
// Reports per-band Total/Active/Dormant/ActiveRatio plus aggregate
// counts and overall active ratio.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record CohortEntity(string Id, int AgeDays, bool Active)
{
    public string Id { get; } = Validate(Id, AgeDays);

    private static string Validate(string id, int age)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Id required.", nameof(id));
        if (age < 0)
            throw new ArgumentOutOfRangeException(nameof(age), "AgeDays must be >= 0.");
        return id;
    }
}

public sealed record CohortBandRow(string Band, int Total, int Active, int Dormant, double ActiveRatio);

public sealed record CohortAgingReport(
    int EntityCount,
    int ActiveCount,
    int DormantCount,
    double OverallActiveRatio,
    IReadOnlyList<CohortBandRow> Rows,
    string Reason);

public static class CohortAgingProjector
{
    private const string Ns = "VL.cog.cohortaging";

    private static readonly (string Label, int LowInclusive, int HighExclusive)[] Bands =
    {
        ("[0,7)",      0,    7),
        ("[7,30)",     7,    30),
        ("[30,90)",    30,   90),
        ("[90,365)",   90,   365),
        ("[365,inf)",  365,  int.MaxValue),
    };

    public static CohortAgingReport Project(IEnumerable<CohortEntity> entities)
    {
        ArgumentNullException.ThrowIfNull(entities);
        var arr = entities.ToArray();

        var rows = new List<CohortBandRow>(Bands.Length);
        foreach (var (label, lo, hi) in Bands)
        {
            int total = 0, active = 0;
            foreach (var e in arr)
            {
                if (e.AgeDays >= lo && e.AgeDays < hi)
                {
                    total++;
                    if (e.Active) active++;
                }
            }
            int dormant = total - active;
            double ratio = total == 0 ? 0 : (double)active / total;
            rows.Add(new CohortBandRow(label, total, active, dormant, ratio));
        }

        int totalActive = arr.Count(e => e.Active);
        int totalDormant = arr.Length - totalActive;
        double overall = arr.Length == 0 ? 0 : (double)totalActive / arr.Length;

        string reason = $"{Ns}: {arr.Length} entit(y/ies) across {Bands.Length} age band(s); active={totalActive}, dormant={totalDormant}, ratio={overall:F3}.";
        return new CohortAgingReport(arr.Length, totalActive, totalDormant, overall, rows, reason);
    }
}
