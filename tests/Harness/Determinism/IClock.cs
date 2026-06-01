using System;

namespace BharatHarness.Determinism;

/// <summary>
/// HARNESS.9 — frozen-time abstraction.  Every scenario receives one of these via
/// <see cref="Scenarios.ScenarioContext"/>; production code that depends on
/// <c>DateTime.UtcNow</c> is refactored over time to take <see cref="IClock"/> from DI
/// (out-of-scope side-PR; harness scenarios that depend on time-sensitive behaviour
/// pin the value via this abstraction).
/// </summary>
public interface IClock
{
    DateTime UtcNow { get; }
}

/// <summary>Pin to a fixed instant — <c>2026-01-01T00:00:00Z</c> by default.</summary>
public sealed class FrozenClock : IClock
{
    public DateTime UtcNow { get; }
    public FrozenClock(DateTime utcNow) => UtcNow = utcNow;
    public static FrozenClock Default => new(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
}

/// <summary>
/// Seeded RNG — identical seed → identical sequence.  Wraps <see cref="System.Random"/>
/// and exposes only the methods the harness scenarios need.
/// </summary>
public sealed class DeterministicRandom
{
    private readonly Random _rng;
    public int Seed { get; }

    public DeterministicRandom(int seed)
    {
        Seed = seed;
        _rng = new Random(seed);
    }

    /// <summary>Stable seed derived from a string (hash code is platform-dependent —
    /// this implementation uses a pinned FNV-1a 32-bit so it is machine-independent).</summary>
    public static DeterministicRandom FromString(string key)
    {
        const uint fnvOffset = 2166136261u;
        const uint fnvPrime  = 16777619u;
        var hash = fnvOffset;
        foreach (var c in key) { hash ^= c; hash *= fnvPrime; }
        return new DeterministicRandom(unchecked((int)hash));
    }

    public int Next(int min, int max) => _rng.Next(min, max);
    public double NextDouble() => _rng.NextDouble();
}
