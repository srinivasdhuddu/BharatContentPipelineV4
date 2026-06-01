using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using SharedLibrary.Models.World;

namespace SceneIntelligenceService.Services;

public sealed record NscLookupResult(bool Hit, Guid? MatchedJobId, int? MatchedVersion, double Score);
public sealed record NscEntry(Guid JobId, int Version, IReadOnlyDictionary<string, double> Vector, string ContentHash);

public interface INeuralStoryboardCache
{
    /// <summary>Register a locked WorldState (must have Script + Reasoning) in the cache.</summary>
    void Register(WorldState locked);
    NscLookupResult Lookup(WorldState probe);
    int Count { get; }
}

/// <summary>
/// Slice 4 implementation — deterministic, pure C#, no external embedding model.
/// Builds a sparse bag-of-tokens vector over script text + reasoning verbs/environment,
/// then scores via cosine similarity. Threshold default 0.92 comes from appsettings.
///
/// Design keeps the interface embedding-agnostic so Slice 8 can swap in CLIP/text-embed.
/// </summary>
public sealed class InMemoryNeuralStoryboardCache : INeuralStoryboardCache
{
    private static readonly Regex _tokenRx = new(@"[a-zA-Z][a-zA-Z]+", RegexOptions.Compiled);
    private static readonly HashSet<string> _stop = new(StringComparer.OrdinalIgnoreCase)
    {
        "the","a","an","and","or","but","of","to","in","on","at","for","with","is","are","was","were",
        "be","been","being","it","its","this","that","these","those","as","by","from","he","she","they",
        "his","her","their","has","have","had"
    };

    private readonly ConcurrentBag<NscEntry> _entries = new();
    private readonly double _threshold;

    public InMemoryNeuralStoryboardCache(Microsoft.Extensions.Configuration.IConfiguration? cfg = null)
    {
        _threshold = cfg?.GetValue<double?>("Nsc:SimilarityThreshold") ?? 0.92;
    }

    public int Count => _entries.Count;

    public void Register(WorldState locked)
    {
        ArgumentNullException.ThrowIfNull(locked);
        var vec = Embed(locked);
        if (vec.Count == 0) return;
        _entries.Add(new NscEntry(locked.JobId, locked.Version, vec, locked.ContentHash));
    }

    public NscLookupResult Lookup(WorldState probe)
    {
        ArgumentNullException.ThrowIfNull(probe);
        var vec = Embed(probe);
        if (vec.Count == 0 || _entries.IsEmpty)
            return new NscLookupResult(false, null, null, 0.0);

        NscEntry? best = null;
        double bestScore = -1.0;
        foreach (var e in _entries)
        {
            var s = Cosine(vec, e.Vector);
            if (s > bestScore) { bestScore = s; best = e; }
        }
        var hit = best is not null && bestScore >= _threshold;
        return new NscLookupResult(hit, hit ? best!.JobId : null, hit ? best!.Version : null, bestScore);
    }

    // ─── internals ───────────────────────────────────────────────────────────

    private static IReadOnlyDictionary<string, double> Embed(WorldState ws)
    {
        var bag = new Dictionary<string, double>(StringComparer.Ordinal);

        if (ws.Script is { } script)
        {
            foreach (var sc in script.Scenes)
            {
                foreach (Match m in _tokenRx.Matches(sc.Text ?? ""))
                {
                    var t = m.Value.ToLowerInvariant();
                    if (_stop.Contains(t) || t.Length < 3) continue;
                    bag[t] = bag.TryGetValue(t, out var v) ? v + 1 : 1;
                }
            }
        }

        if (ws.Reasoning is { } reasoning)
        {
            foreach (var kv in reasoning.PerScene)
            {
                var r = kv.Value;
                foreach (var verb in r.Verbs) Bump(bag, "v:" + verb.Verb.ToLowerInvariant(), 2.0);
                Bump(bag, "env:" + r.Environment.ToLowerInvariant(), 2.0);
                Bump(bag, "wx:" + r.Weather, 1.5);
                Bump(bag, "tod:" + r.TimeOfDay, 1.0);
                Bump(bag, "emo:" + r.DominantEmotion, 1.5);
            }
        }

        // L2 normalize for cosine stability.
        double norm = Math.Sqrt(bag.Values.Sum(v => v * v));
        if (norm <= 0) return bag;
        return bag.ToDictionary(p => p.Key, p => p.Value / norm);
    }

    private static void Bump(Dictionary<string, double> bag, string k, double w)
        => bag[k] = bag.TryGetValue(k, out var v) ? v + w : w;

    private static double Cosine(IReadOnlyDictionary<string, double> a, IReadOnlyDictionary<string, double> b)
    {
        // Both vectors are L2-normalized → cosine == dot product.
        var (small, big) = a.Count < b.Count ? (a, b) : (b, a);
        double dot = 0.0;
        foreach (var kv in small)
            if (big.TryGetValue(kv.Key, out var bv)) dot += kv.Value * bv;
        return dot;
    }
}
