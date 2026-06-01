// ============================================================================
// PlaybookExtractor — Innovation 5.9z
// ============================================================================
// 48TH FUSION. The PLAYBOOK-EXTRACTION axis. Given a list of resolved
// incidents — each with a symptom label and the ordered fix sequence
// that resolved it — group by symptom and elect the canonical
// playbook: the fix sequence that occurred most often. Confidence is
// the share of incidents under the symptom that match the canonical
// sequence.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ResolvedIncident(string Symptom, IReadOnlyList<string> FixSteps);

public sealed record PlaybookEntry(
    string Symptom,
    IReadOnlyList<string> CanonicalFix,
    int Occurrences,
    int Total,
    double Confidence);

public sealed record PlaybookReport(
    IReadOnlyList<PlaybookEntry> Playbooks,
    int SymptomCount,
    int TotalIncidents,
    string Reason);

public static class PlaybookExtractor
{
    private const string Ns = "VL.cog.playbook";
    private const string Sep = " > ";

    public static PlaybookReport Extract(IReadOnlyList<ResolvedIncident> incidents)
    {
        ArgumentNullException.ThrowIfNull(incidents);

        var bySymptom = new Dictionary<string, Dictionary<string, (string[] Steps, int Count)>>(StringComparer.Ordinal);
        var totals = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var inc in incidents)
        {
            if (inc is null) throw new ArgumentException("Incident is null.", nameof(incidents));
            var symptom = inc.Symptom ?? string.Empty;
            var stepsArr = (inc.FixSteps ?? Array.Empty<string>())
                .Select(s => s ?? string.Empty).ToArray();
            var key = string.Join(Sep, stepsArr);

            if (!bySymptom.TryGetValue(symptom, out var bucket))
            {
                bucket = new Dictionary<string, (string[], int)>(StringComparer.Ordinal);
                bySymptom[symptom] = bucket;
            }
            if (bucket.TryGetValue(key, out var entry))
                bucket[key] = (entry.Steps, entry.Count + 1);
            else
                bucket[key] = (stepsArr, 1);

            totals[symptom] = totals.TryGetValue(symptom, out var t) ? t + 1 : 1;
        }

        var playbooks = bySymptom
            .Select(kv =>
            {
                var canonical = kv.Value
                    .OrderByDescending(e => e.Value.Count)
                    .ThenBy(e => e.Key, StringComparer.Ordinal)
                    .First();
                var total = totals[kv.Key];
                var occ = canonical.Value.Count;
                var conf = total == 0 ? 0.0 : (double)occ / total;
                return new PlaybookEntry(kv.Key, canonical.Value.Steps, occ, total, conf);
            })
            .OrderByDescending(p => p.Confidence)
            .ThenByDescending(p => p.Total)
            .ThenBy(p => p.Symptom, StringComparer.Ordinal)
            .ToArray();

        return new PlaybookReport(
            Playbooks: playbooks,
            SymptomCount: playbooks.Length,
            TotalIncidents: incidents.Count,
            Reason: $"{Ns}: {playbooks.Length} symptom(s) over {incidents.Count} incident(s).");
    }
}
