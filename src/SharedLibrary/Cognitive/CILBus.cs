using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Cognitive;

/// <summary>
/// COGNITIVE-LOCK Phase 7 — Cognitive Intelligence Layer foundations.
///
/// CILBus is the proposal-only cognitive surface. It NEVER decides;
/// the deterministic kernel still picks. CIL only proposes scored
/// candidates with reasons + counterfactuals.
///
/// Five hard constraints (enforced here):
///  1. Behind determinism — Predict(...) is pure given (model, input, seed).
///  2. Seed-replayable cache — keyed by (seed, weightsHash, canonicalInputHash).
///  3. Reason-trace + counterfactual on every output.
///  4. Privacy-budget hook — IPrivacyGate seam (Phase 12 wires it in).
///  5. Provenance — CognitiveDigest is Blake2b over the canonical
///     output bytes; embeddable into ProvenanceClaim.
/// </summary>

/// <summary>Pinned, frozen model description. <c>WeightsHash</c> is the only
/// thing that distinguishes one model version from another inside the cache.
/// </summary>
public sealed record CognitiveModelVersion(
    string Name,
    string SemVer,
    string WeightsHash,
    long TrainedOnSeed)
{
    public string Token => $"{Name}@{SemVer}#{WeightsHash[..Math.Min(12, WeightsHash.Length)]}";
}

/// <summary>One scored candidate with its reason chain.</summary>
public sealed record CognitiveCandidate<T>(
    T Value,
    double Score,
    IReadOnlyList<string> Reasons);

/// <summary>Output of a cognitive inference call. Carries the top
/// candidate, all candidates, the score gap (top-1 minus top-2,
/// proxy for confidence), the canonical counterfactual (top-2), and
/// a Blake2b-256 digest over the canonical output bytes.</summary>
public sealed record CognitivePrediction<T>(
    CognitiveCandidate<T> Top,
    IReadOnlyList<CognitiveCandidate<T>> AllScores,
    double TopGap,
    CognitiveCandidate<T>? Counterfactual,
    string CognitiveDigest,
    CognitiveModelVersion Model,
    string Reason);

/// <summary>Pure model interface. Implementations MUST be deterministic
/// given (input, seed). No clocks, no globals, no randomness outside
/// SeedService-derived sub-seeds.</summary>
public interface ICognitiveModel<TInput, TOutput>
{
    CognitiveModelVersion Version { get; }
    /// <summary>Stable canonical-JSON bytes of the input. Two equal
    /// inputs MUST produce byte-equal canonical bytes.</summary>
    byte[] CanonicalInput(TInput input);
    /// <summary>Score every candidate deterministically. Caller is
    /// responsible for ranking + digest. Returned reasons must echo
    /// the model's namespace.</summary>
    IReadOnlyList<CognitiveCandidate<TOutput>> Score(TInput input, long seed);
}

/// <summary>Inference cache contract. Same key ⇒ same prediction bytes.</summary>
public interface ICognitiveInferenceCache
{
    bool TryGet(string key, out byte[] payload);
    void Put(string key, byte[] payload);
    int HitCount { get; }
    int MissCount { get; }
}

public sealed class InMemoryCognitiveInferenceCache : ICognitiveInferenceCache
{
    private readonly Dictionary<string, byte[]> _store = new();
    private int _hits;
    private int _misses;
    public int HitCount => _hits;
    public int MissCount => _misses;

    public bool TryGet(string key, out byte[] payload)
    {
        if (_store.TryGetValue(key, out var v))
        {
            _hits++;
            payload = v;
            return true;
        }
        _misses++;
        payload = Array.Empty<byte>();
        return false;
    }

    public void Put(string key, byte[] payload) => _store[key] = payload;
}

/// <summary>Phase-12 seam. Phase 7 ships a pass-through implementation;
/// Phase 12 wires this into PrivacyBudgetLedger.</summary>
public interface IPrivacyGate
{
    /// <summary>Returns true if inference is allowed; false if the
    /// scope is frozen (budget exhausted). When false, the bus emits a
    /// frozen prediction with NaN scores and a frozen reason.</summary>
    bool Allow(string scope, out string reason);
}

public sealed class AlwaysAllowPrivacyGate : IPrivacyGate
{
    public bool Allow(string scope, out string reason) { reason = $"VL.cog.cil.privacy allow scope={scope}"; return true; }
}

public static class CILBus
{
    private const string Ns = "VL.cog.cil.bus";
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
    };

    public static string CacheKey(CognitiveModelVersion model, byte[] canonicalInput, long seed)
    {
        if (model is null) throw new ArgumentNullException(nameof(model));
        var inputHash = Blake2bHash.Hash(canonicalInput, 32);
        var inputHex = Convert.ToHexString(inputHash.Digest);
        return $"{model.Name}|{model.WeightsHash}|seed={seed}|in={inputHex}";
    }

    /// <summary>Run a cognitive inference. Pure given (model, input,
    /// seed, gate decision). Caches by canonical-input hash.</summary>
    public static CognitivePrediction<TOutput> Predict<TInput, TOutput>(
        ICognitiveModel<TInput, TOutput> model,
        TInput input,
        long seed,
        ICognitiveInferenceCache cache,
        IPrivacyGate? privacyGate = null,
        string privacyScope = "cil:default")
    {
        if (model is null) throw new ArgumentNullException(nameof(model));
        if (cache is null) throw new ArgumentNullException(nameof(cache));
        privacyGate ??= new AlwaysAllowPrivacyGate();

        if (!privacyGate.Allow(privacyScope, out var freezeReason))
        {
            return Frozen<TOutput>(model.Version, freezeReason);
        }

        byte[] canonical = model.CanonicalInput(input);
        string key = CacheKey(model.Version, canonical, seed);

        if (cache.TryGet(key, out var cached))
        {
            return Deserialise<TOutput>(cached, model.Version, $"{Ns} cache=hit key={key[..Math.Min(48, key.Length)]}");
        }

        var scored = model.Score(input, seed);
        if (scored is null || scored.Count == 0)
            throw new InvalidOperationException($"{Ns} model returned no candidates.");

        var ranked = scored.OrderByDescending(c => c.Score).ToList();
        var top = ranked[0];
        var counterfactual = ranked.Count >= 2 ? ranked[1] : null;
        double gap = counterfactual is null ? top.Score : top.Score - counterfactual.Score;

        // Canonical output bytes for digest + cache.
        var serialisable = new
        {
            model = new { model.Version.Name, model.Version.SemVer, model.Version.WeightsHash, model.Version.TrainedOnSeed },
            seed,
            ranked = ranked.Select(c => new { score = c.Score, value = c.Value, reasons = c.Reasons }),
        };
        byte[] outBytes = SerialiseCanonical(serialisable);
        var digest = Blake2bHash.Hash(outBytes, 32);
        string digestHex = Convert.ToHexString(digest.Digest);

        var pred = new CognitivePrediction<TOutput>(
            Top: top,
            AllScores: ranked,
            TopGap: gap,
            Counterfactual: counterfactual,
            CognitiveDigest: digestHex,
            Model: model.Version,
            Reason: $"{Ns} model={model.Version.Token} top={top.Score:F4} gap={gap:F4} digest={digestHex[..16]} cache=miss");

        cache.Put(key, SerialisePrediction(pred));
        return pred;
    }

    /// <summary>Build a frozen prediction for budget-exhausted scopes.</summary>
    public static CognitivePrediction<T> Frozen<T>(CognitiveModelVersion model, string reason)
    {
        var nan = new CognitiveCandidate<T>(default!, double.NaN, new[] { $"VL.cog.cil.frozen {reason}" });
        return new CognitivePrediction<T>(
            Top: nan,
            AllScores: new[] { nan },
            TopGap: double.NaN,
            Counterfactual: null,
            CognitiveDigest: "",
            Model: model,
            Reason: $"{Ns} frozen {reason}");
    }

    private static byte[] SerialiseCanonical(object obj)
    {
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            JsonSerializer.Serialize(writer, obj, JsonOpts);
        }
        return ms.ToArray();
    }

    private static byte[] SerialisePrediction<T>(CognitivePrediction<T> p)
    {
        var packet = new
        {
            top = new { score = p.Top.Score, value = p.Top.Value, reasons = p.Top.Reasons },
            allScores = p.AllScores.Select(c => new { score = c.Score, value = c.Value, reasons = c.Reasons }),
            topGap = p.TopGap,
            counterfactual = p.Counterfactual is null ? null : new { score = p.Counterfactual.Score, value = p.Counterfactual.Value, reasons = p.Counterfactual.Reasons },
            cognitiveDigest = p.CognitiveDigest,
            reason = p.Reason,
        };
        return SerialiseCanonical(packet);
    }

    private static CognitivePrediction<T> Deserialise<T>(byte[] bytes, CognitiveModelVersion model, string overrideReason)
    {
        using var doc = JsonDocument.Parse(bytes);
        var root = doc.RootElement;

        CognitiveCandidate<T> ReadCand(JsonElement e)
        {
            var score = e.GetProperty("score").GetDouble();
            var value = JsonSerializer.Deserialize<T>(e.GetProperty("value").GetRawText(), JsonOpts)!;
            var reasons = new List<string>();
            foreach (var r in e.GetProperty("reasons").EnumerateArray()) reasons.Add(r.GetString()!);
            return new CognitiveCandidate<T>(value, score, reasons);
        }

        var top = ReadCand(root.GetProperty("top"));
        var all = new List<CognitiveCandidate<T>>();
        foreach (var c in root.GetProperty("allScores").EnumerateArray()) all.Add(ReadCand(c));
        double gap = root.GetProperty("topGap").GetDouble();
        CognitiveCandidate<T>? cf = null;
        if (root.TryGetProperty("counterfactual", out var cfEl) && cfEl.ValueKind == JsonValueKind.Object)
            cf = ReadCand(cfEl);
        string digest = root.GetProperty("cognitiveDigest").GetString() ?? "";
        return new CognitivePrediction<T>(top, all, gap, cf, digest, model, overrideReason);
    }
}
