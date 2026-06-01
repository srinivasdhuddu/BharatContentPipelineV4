// Bharat Cinema OS · E9.T4 — Twin CIL#2 prediction cache.

using System.Collections.Concurrent;
using SharedLibrary.Intelligence.TwinReal.V1.Predictor;

namespace SharedLibrary.Intelligence.TwinReal.V1.Cache;

public sealed record TwinCacheKey(
    long SeedMicro,
    string WeightsHashBlake2b,
    string InputHashBlake2b);

public static class TwinPredictionCache
{
    public const string Ns = "cinema.twin.real.cache";

    private static readonly ConcurrentDictionary<TwinCacheKey, TwinPrediction> Store = new();

    public static bool TryGet(TwinCacheKey key, out TwinPrediction prediction)
    {
        if (Store.TryGetValue(key, out var found))
        {
            prediction = found;
            return true;
        }
        prediction = default!;
        return false;
    }

    public static void Put(TwinCacheKey key, TwinPrediction prediction)
    {
        Store[key] = prediction;
    }

    public static void Clear() => Store.Clear();

    public static int Count => Store.Count;

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
