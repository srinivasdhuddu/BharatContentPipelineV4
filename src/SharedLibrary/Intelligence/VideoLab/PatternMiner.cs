// ============================================================================
// PatternMiner — Innovation 5.9y
// ============================================================================
// 47TH FUSION. The PATTERN-MINING axis. Given a corpus of incident
// sequences — each an ordered list of step names — mine the contiguous
// n-grams (window size N) that occur at least MinSupport times across
// the corpus. The mined motifs become reusable evidence for runbooks.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record IncidentSequence(string IncidentId, IReadOnlyList<string> Steps);

public sealed record MiningPolicy(int WindowSize = 2, int MinSupport = 2)
{
    public int WindowSize { get; init; } = WindowSize >= 1
        ? WindowSize
        : throw new ArgumentOutOfRangeException(nameof(WindowSize));

    public int MinSupport { get; init; } = MinSupport >= 1
        ? MinSupport
        : throw new ArgumentOutOfRangeException(nameof(MinSupport));

    public static MiningPolicy Default { get; } = new();
}

public sealed record MinedPattern(string Key, IReadOnlyList<string> Steps, int Count);

public sealed record PatternMiningReport(
    IReadOnlyList<MinedPattern> Patterns,
    int PatternCount,
    int TotalSequences,
    string Reason,
    MiningPolicy AppliedPolicy);

public static class PatternMiner
{
    private const string Ns = "VL.cog.pattern";
    private const string Sep = " > ";

    public static PatternMiningReport Mine(
        IReadOnlyList<IncidentSequence> sequences,
        MiningPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(sequences);
        var p = policy ?? MiningPolicy.Default;

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var firsts = new Dictionary<string, string[]>(StringComparer.Ordinal);

        foreach (var s in sequences)
        {
            if (s is null) throw new ArgumentException("Sequence is null.", nameof(sequences));
            if (s.Steps is null) continue;
            var steps = s.Steps;
            if (steps.Count < p.WindowSize) continue;
            for (int i = 0; i + p.WindowSize <= steps.Count; i++)
            {
                var window = new string[p.WindowSize];
                for (int j = 0; j < p.WindowSize; j++) window[j] = steps[i + j] ?? string.Empty;
                var key = string.Join(Sep, window);
                if (counts.TryGetValue(key, out var c))
                {
                    counts[key] = c + 1;
                }
                else
                {
                    counts[key] = 1;
                    firsts[key] = window;
                }
            }
        }

        var patterns = counts
            .Where(kv => kv.Value >= p.MinSupport)
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => new MinedPattern(kv.Key, firsts[kv.Key], kv.Value))
            .ToArray();

        return new PatternMiningReport(
            Patterns: patterns,
            PatternCount: patterns.Length,
            TotalSequences: sequences.Count,
            Reason: $"{Ns}: window={p.WindowSize}, support>={p.MinSupport}; {patterns.Length} pattern(s) over {sequences.Count} sequence(s).",
            AppliedPolicy: p);
    }
}
