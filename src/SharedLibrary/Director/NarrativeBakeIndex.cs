// BCOS-D12 — NarrativeBakeIndex (I-1 made real).
//
// Seed-replayable inference cache keyed by:
//   (seed, modelVersion.weightsHash, scriptCanonicalHashBlake2b)
// per CIL constraint #2.
//
// CIL constraint #4 (privacy budget): when the lookup scope is frozen
// (PrivacyBudget.IsFrozen == true) the verdict is a sentinel
//   { Outcome=FrozenScope, ScoreNaN=true, Reason="…|frozen-scope:<key>" }
// — never a hit, never a write. Frozen scope is observable in Reason.
//
// Reason namespace: "VL.cog.dir.narrative.bake".
// Charter: sealed records, primary-ctor only, no body validators,
//          pure-static, deterministic, no IO, no clock.

using System.Globalization;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Director;

/// <summary>Deterministic key per CIL constraint #2.</summary>
public sealed record NarrativeBakeKey(
    long Seed,
    string ModelVersionWeightsHash,
    string ScriptCanonicalHashBlake2b)
{
    public string CanonicalHashHex() => NarrativeBakeKeyCanonicalizer.HashHex(this);
    public string CanonicalText()    => NarrativeBakeKeyCanonicalizer.CanonicalText(this);
}

/// <summary>Pure-static canonicalizer for <see cref="NarrativeBakeKey"/>.</summary>
public static class NarrativeBakeKeyCanonicalizer
{
    public static string CanonicalText(NarrativeBakeKey k)
    {
        ArgumentNullException.ThrowIfNull(k);
        return string.Create(CultureInfo.InvariantCulture,
            $"v1|narrative|{k.Seed}|{k.ModelVersionWeightsHash}|{k.ScriptCanonicalHashBlake2b}");
    }

    public static string HashHex(NarrativeBakeKey k)
    {
        var bytes  = Encoding.UTF8.GetBytes(CanonicalText(k));
        var result = Blake2bHash.Hash(bytes, 32);
        var sb = new StringBuilder(64);
        foreach (var b in result.Digest) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }
}

/// <summary>One materialised narrative-bake entry. Score is the cached
/// model output (e.g. predicted-outcome scalar). ContentBlobPathHint is
/// the offline blob reference (deferred to BCOS-W to persist).</summary>
public sealed record NarrativeBakeEntry(
    NarrativeBakeKey Key,
    double Score,
    string ContentBlobPathHint,
    DateTimeOffset BakedAtUtc);

/// <summary>Privacy budget per CIL constraint #4. When frozen,
/// the index refuses lookups with NaN + frozen reason.</summary>
public sealed record PrivacyBudget(bool IsFrozen, string FrozenReason);

public enum NarrativeBakeOutcome
{
    Hit = 0,
    Miss = 1,
    FrozenScope = 2
}

/// <summary>Verdict from <see cref="NarrativeBakeIndex.Lookup"/>.</summary>
public sealed record NarrativeBakeVerdict(
    NarrativeBakeOutcome Outcome,
    string KeyHashHex,
    double Score,
    NarrativeBakeEntry? Entry,
    string Reason);

/// <summary>Store contract.</summary>
public interface INarrativeBakeStore
{
    NarrativeBakeEntry? TryGet(string keyHashHex);
    bool TryAdd(string keyHashHex, NarrativeBakeEntry entry);
}

/// <summary>In-memory impl for tests + dev. Persistent impl deferred to BCOS-W.</summary>
public sealed class InMemoryNarrativeBakeStore : INarrativeBakeStore
{
    private readonly Dictionary<string, NarrativeBakeEntry> _by = new(StringComparer.Ordinal);

    public InMemoryNarrativeBakeStore() { }

    public InMemoryNarrativeBakeStore(IEnumerable<NarrativeBakeEntry> seed)
    {
        ArgumentNullException.ThrowIfNull(seed);
        foreach (var e in seed)
        {
            var h = NarrativeBakeKeyCanonicalizer.HashHex(e.Key);
            _by[h] = e;
        }
    }

    public NarrativeBakeEntry? TryGet(string keyHashHex)
        => _by.TryGetValue(keyHashHex, out var v) ? v : null;

    public bool TryAdd(string keyHashHex, NarrativeBakeEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (_by.ContainsKey(keyHashHex)) return false;
        _by[keyHashHex] = entry;
        return true;
    }
}

/// <summary>Pure-static lookup + store helper.</summary>
public static class NarrativeBakeIndex
{
    /// <summary>Public so reason strings + tests can bind to it.</summary>
    public const string Ns = "VL.cog.dir.narrative.bake";

    /// <summary>Open (non-frozen) budget shortcut.</summary>
    public static readonly PrivacyBudget Open = new(false, "");

    /// <summary>Lookup one key under the supplied privacy budget.</summary>
    public static NarrativeBakeVerdict Lookup(
        NarrativeBakeKey key, INarrativeBakeStore store, PrivacyBudget budget)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(budget);

        var hex = NarrativeBakeKeyCanonicalizer.HashHex(key);

        if (budget.IsFrozen)
        {
            var fr = string.IsNullOrEmpty(budget.FrozenReason) ? "frozen" : budget.FrozenReason;
            return new NarrativeBakeVerdict(
                NarrativeBakeOutcome.FrozenScope,
                hex,
                double.NaN,
                Entry: null,
                Reason: $"{Ns}|frozen-scope:{hex}:{fr}");
        }

        var entry = store.TryGet(hex);
        if (entry is null)
        {
            return new NarrativeBakeVerdict(
                NarrativeBakeOutcome.Miss,
                hex,
                double.NaN,
                Entry: null,
                Reason: $"{Ns}|miss:{hex}");
        }

        return new NarrativeBakeVerdict(
            NarrativeBakeOutcome.Hit,
            hex,
            entry.Score,
            Entry: entry,
            Reason: $"{Ns}|hit:{hex}");
    }

    /// <summary>Store-write under the privacy budget. Frozen scope refuses with NaN.</summary>
    public static NarrativeBakeVerdict Store(
        NarrativeBakeKey key, double score, string contentBlobPathHint,
        DateTimeOffset bakedAtUtc, INarrativeBakeStore store, PrivacyBudget budget)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(budget);

        var hex = NarrativeBakeKeyCanonicalizer.HashHex(key);

        if (budget.IsFrozen)
        {
            var fr = string.IsNullOrEmpty(budget.FrozenReason) ? "frozen" : budget.FrozenReason;
            return new NarrativeBakeVerdict(
                NarrativeBakeOutcome.FrozenScope,
                hex,
                double.NaN,
                Entry: null,
                Reason: $"{Ns}|frozen-scope:{hex}:{fr}");
        }

        var entry = new NarrativeBakeEntry(key, score, contentBlobPathHint ?? "", bakedAtUtc);
        var added = store.TryAdd(hex, entry);
        return new NarrativeBakeVerdict(
            added ? NarrativeBakeOutcome.Hit : NarrativeBakeOutcome.Miss,
            hex,
            score,
            Entry: entry,
            Reason: added
                ? $"{Ns}|stored:{hex}"
                : $"{Ns}|already-present:{hex}");
    }
}
