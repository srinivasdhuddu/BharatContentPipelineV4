// Bharat Cinema OS · E15.T4 — Hash-keyed taste cache key.

namespace SharedLibrary.Intelligence.Taste.V1.Cache;

public sealed record TasteCacheKey(
    string WeightsHashBlake2b,
    string InputHashBlake2b);
