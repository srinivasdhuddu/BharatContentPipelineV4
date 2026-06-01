using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ColdStartUser
{
    public string Id { get; }
    public string Cohort { get; }
    public IReadOnlyDictionary<string, double?> Features { get; }

    public ColdStartUser(string id, string cohort, IReadOnlyDictionary<string, double?> features)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Id is required.", nameof(id));
        if (string.IsNullOrWhiteSpace(cohort))
            throw new ArgumentException("Cohort is required.", nameof(cohort));
        if (features is null) throw new ArgumentNullException(nameof(features));
        if (features.Count == 0)
            throw new ArgumentException("Features required.", nameof(features));
        foreach (var kv in features)
        {
            if (kv.Value.HasValue && (double.IsNaN(kv.Value.Value) || double.IsInfinity(kv.Value.Value)))
                throw new ArgumentException("Feature values must be finite when present.", nameof(features));
        }
        Id = id;
        Cohort = cohort;
        Features = features;
    }
}

public sealed record ColdStartImputeRow(
    string UserId,
    string Cohort,
    string Feature,
    double Value,
    bool Imputed,
    string Source);

public sealed record ColdStartImputationReport(
    int UserCount,
    int FeatureCount,
    int ImputedCount,
    int CohortFallbackCount,
    int GlobalFallbackCount,
    IReadOnlyList<ColdStartImputeRow> Rows,
    string Reason);

public static class ColdStartImputer
{
    private const string Ns = "VL.cog.coldstart";

    public static ColdStartImputationReport Impute(IEnumerable<ColdStartUser> users)
    {
        if (users is null) throw new ArgumentNullException(nameof(users));
        var list = users.ToList();
        if (list.Count == 0)
            throw new ArgumentException("At least 1 user is required.", nameof(users));

        var allFeatures = list.SelectMany(u => u.Features.Keys)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToList();

        // Cohort means
        var cohortAccum = new Dictionary<string, Dictionary<string, (double sum, int n)>>(StringComparer.Ordinal);
        var globalAccum = new Dictionary<string, (double sum, int n)>(StringComparer.Ordinal);
        foreach (var u in list)
        {
            if (!cohortAccum.TryGetValue(u.Cohort, out var cmap))
            {
                cmap = new Dictionary<string, (double, int)>(StringComparer.Ordinal);
                cohortAccum[u.Cohort] = cmap;
            }
            foreach (var f in allFeatures)
            {
                if (u.Features.TryGetValue(f, out var v) && v.HasValue)
                {
                    var (cs, cn) = cmap.TryGetValue(f, out var c) ? c : (0, 0);
                    cmap[f] = (cs + v.Value, cn + 1);
                    var (gs, gn) = globalAccum.TryGetValue(f, out var g) ? g : (0, 0);
                    globalAccum[f] = (gs + v.Value, gn + 1);
                }
            }
        }

        var rows = new List<ColdStartImputeRow>(list.Count * allFeatures.Count);
        int imputed = 0, cohortFb = 0, globalFb = 0;
        foreach (var u in list)
        {
            var cmap = cohortAccum[u.Cohort];
            foreach (var f in allFeatures)
            {
                if (u.Features.TryGetValue(f, out var v) && v.HasValue)
                {
                    rows.Add(new ColdStartImputeRow(u.Id, u.Cohort, f, v.Value, false, "observed"));
                    continue;
                }
                if (cmap.TryGetValue(f, out var c) && c.n > 0)
                {
                    rows.Add(new ColdStartImputeRow(u.Id, u.Cohort, f, c.sum / c.n, true, "cohort"));
                    imputed++;
                    cohortFb++;
                    continue;
                }
                if (globalAccum.TryGetValue(f, out var g) && g.n > 0)
                {
                    rows.Add(new ColdStartImputeRow(u.Id, u.Cohort, f, g.sum / g.n, true, "global"));
                    imputed++;
                    globalFb++;
                    continue;
                }
                rows.Add(new ColdStartImputeRow(u.Id, u.Cohort, f, 0, true, "zero"));
                imputed++;
            }
        }

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} users={1} features={2} imputed={3} cohortFb={4} globalFb={5}",
            Ns, list.Count, allFeatures.Count, imputed, cohortFb, globalFb);

        return new ColdStartImputationReport(
            list.Count, allFeatures.Count, imputed, cohortFb, globalFb, rows, reason);
    }
}
