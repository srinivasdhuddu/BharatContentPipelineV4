using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record MotifRow(string Motif, int Length, int Count);

public sealed record MotifExtractionReport(
    int SequenceLength,
    int MotifLength,
    int DistinctCount,
    int RepeatedCount,
    string TopMotif,
    int TopCount,
    IReadOnlyList<MotifRow> Top,
    string Reason);

public static class MotifExtractor
{
    private const string Ns = "VL.cog.motif";

    public static MotifExtractionReport Extract(string sequence, int motifLength, int topK = 10)
    {
        if (sequence is null) throw new ArgumentNullException(nameof(sequence));
        if (motifLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(motifLength), "Motif length must be positive.");
        if (topK <= 0)
            throw new ArgumentOutOfRangeException(nameof(topK), "topK must be positive.");
        if (sequence.Length < motifLength)
            throw new ArgumentException("Sequence shorter than motif length.", nameof(sequence));

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        int slides = sequence.Length - motifLength + 1;
        for (int i = 0; i < slides; i++)
        {
            var motif = sequence.Substring(i, motifLength);
            counts[motif] = counts.TryGetValue(motif, out var c) ? c + 1 : 1;
        }

        var rows = counts
            .Select(kv => new MotifRow(kv.Key, motifLength, kv.Value))
            .OrderByDescending(r => r.Count)
            .ThenBy(r => r.Motif, StringComparer.Ordinal)
            .ToList();

        int repeated = rows.Count(r => r.Count > 1);
        var top = rows.Take(topK).ToList();
        string topMotif = rows[0].Motif;
        int topCount = rows[0].Count;

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} seqLen={1} motifLen={2} distinct={3} repeated={4} topK={5} top={6} topCount={7}",
            Ns, sequence.Length, motifLength, rows.Count, repeated, topK, topMotif, topCount);

        return new MotifExtractionReport(
            sequence.Length, motifLength, rows.Count, repeated, topMotif, topCount, top, reason);
    }
}
