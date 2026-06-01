// ============================================================================
// SimilarIncidentRetriever — Innovation 5.9aa
// ============================================================================
// 49TH FUSION. The SIMILARITY-RETRIEVAL axis. Given a query tag set
// and a corpus of past incidents each carrying a tag set, compute
// Jaccard similarity J(A,B) = |A∩B| / |A∪B| and return the top-K
// candidates whose similarity meets MinSimilarity. Empty union yields
// 0 (no shared evidence).
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record TaggedIncident(string IncidentId, IReadOnlyList<string> Tags);

public sealed record RetrievalPolicy(int TopK = 5, double MinSimilarity = 0.0)
{
    public int TopK { get; init; } = TopK >= 1
        ? TopK
        : throw new ArgumentOutOfRangeException(nameof(TopK));

    public double MinSimilarity { get; init; } = MinSimilarity is >= 0 and <= 1
        ? MinSimilarity
        : throw new ArgumentOutOfRangeException(nameof(MinSimilarity));

    public static RetrievalPolicy Default { get; } = new();
}

public sealed record SimilarityMatch(
    string IncidentId,
    int Intersection,
    int Union,
    double Similarity);

public sealed record SimilarityReport(
    IReadOnlyList<SimilarityMatch> Matches,
    int MatchCount,
    int CorpusSize,
    string Reason,
    RetrievalPolicy AppliedPolicy);

public static class SimilarIncidentRetriever
{
    private const string Ns = "VL.cog.similarity";

    public static SimilarityReport Retrieve(
        IReadOnlyList<string> queryTags,
        IReadOnlyList<TaggedIncident> corpus,
        RetrievalPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(queryTags);
        ArgumentNullException.ThrowIfNull(corpus);
        var p = policy ?? RetrievalPolicy.Default;

        var query = new HashSet<string>(queryTags.Select(t => t ?? string.Empty), StringComparer.Ordinal);

        var ranked = new List<SimilarityMatch>(corpus.Count);
        foreach (var inc in corpus)
        {
            if (inc is null) throw new ArgumentException("Incident is null.", nameof(corpus));
            var tags = new HashSet<string>(
                (inc.Tags ?? Array.Empty<string>()).Select(t => t ?? string.Empty),
                StringComparer.Ordinal);

            int inter = 0;
            foreach (var t in query) if (tags.Contains(t)) inter++;
            int union = query.Count + tags.Count - inter;
            double sim = union == 0 ? 0.0 : (double)inter / union;

            ranked.Add(new SimilarityMatch(inc.IncidentId ?? string.Empty, inter, union, sim));
        }

        var matches = ranked
            .Where(m => m.Similarity >= p.MinSimilarity)
            .OrderByDescending(m => m.Similarity)
            .ThenBy(m => m.IncidentId, StringComparer.Ordinal)
            .Take(p.TopK)
            .ToArray();

        return new SimilarityReport(
            Matches: matches,
            MatchCount: matches.Length,
            CorpusSize: corpus.Count,
            Reason: $"{Ns}: |Q|={query.Count}; {matches.Length} match(es) over {corpus.Count} incident(s); minSim={p.MinSimilarity:0.000}, topK={p.TopK}.",
            AppliedPolicy: p);
    }
}
