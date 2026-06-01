// Bharat Cinema OS · E15.T4 — Hash-keyed evaluation cache.
//
// CIL #2: seed-replayable inference cache keyed by
// (weightsHashBlake2b, inputHashBlake2b). On Store: re-verify the
// signed evaluation and assert it binds to the constructed key.
// On TryLookup: re-verify before returning.

using System;
using System.Collections.Concurrent;
using System.Numerics;
using SharedLibrary.Intelligence.Taste.V1.Evaluator;

namespace SharedLibrary.Intelligence.Taste.V1.Cache;

public static class TasteEvaluationCache
{
    public const string Ns = "cinema.taste.cache";

    private static readonly ConcurrentDictionary<TasteCacheKey, TasteEvaluation> Entries = new();

    public static void Store(TasteEvaluation eval, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(eval);
        if (!TasteEvaluator.Verify(eval, e, n))
            throw new InvalidOperationException(Reason("evaluation-unsigned"));
        var key = new TasteCacheKey(eval.WeightsHashBlake2b, eval.InputHashBlake2b);
        if (!string.Equals(key.WeightsHashBlake2b, eval.WeightsHashBlake2b, StringComparison.Ordinal)
            || !string.Equals(key.InputHashBlake2b, eval.InputHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("key-mismatch"));
        Entries[key] = eval;
    }

    public static bool TryLookup(TasteCacheKey key, BigInteger e, BigInteger n, out TasteEvaluation eval)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!Entries.TryGetValue(key, out var found))
        {
            eval = default!;
            return false;
        }
        if (!TasteEvaluator.Verify(found, e, n))
            throw new InvalidOperationException(Reason("evaluation-unsigned"));
        if (!string.Equals(found.WeightsHashBlake2b, key.WeightsHashBlake2b, StringComparison.Ordinal)
            || !string.Equals(found.InputHashBlake2b, key.InputHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("key-mismatch"));
        eval = found;
        return true;
    }

    public static int Count => Entries.Count;
    public static void Clear() => Entries.Clear();

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
