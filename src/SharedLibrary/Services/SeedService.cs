using System;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Services;

/// <summary>
/// INNOVATION-LOCK Phase 1.1 — single deterministic seed source for the
/// entire BCP-V3 pipeline. Every random decision in every service must
/// derive its RNG from this service so two runs of the same job with the
/// same master seed produce byte-identical recipes and content-identical
/// MP4s. The derivation is a stable hash so seeds are independent across
/// stages but reproducible within a stage.
///
/// Contract:
///   masterSeed     -> declared on job creation (or derived from JobId).
///   DeriveStage(s) -> int seed for stage s, deterministic across runs.
///   DerivePrimitive(s, p) -> int seed for primitive p inside stage s.
///   NewRandom(seed)       -> System.Random bound to that seed.
/// </summary>
public sealed class SeedService : ISeedService
{
    private readonly long _masterSeed;

    public SeedService(long masterSeed) => _masterSeed = masterSeed;

    public long MasterSeed => _masterSeed;

    public static long FromJobId(string jobId)
    {
        if (string.IsNullOrWhiteSpace(jobId)) throw new ArgumentException("jobId required.", nameof(jobId));
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes(jobId), hash);
        return BitConverter.ToInt64(hash);
    }

    public int DeriveStage(string stage)
    {
        if (string.IsNullOrWhiteSpace(stage)) throw new ArgumentException("stage required.", nameof(stage));
        return Mix(_masterSeed, stage);
    }

    public int DerivePrimitive(string stage, string primitive)
    {
        if (string.IsNullOrWhiteSpace(primitive)) throw new ArgumentException("primitive required.", nameof(primitive));
        return Mix(_masterSeed, stage + ":" + primitive);
    }

    public Random NewRandom(int seed) => new(seed);

    private static int Mix(long master, string label)
    {
        Span<byte> input = stackalloc byte[8 + Encoding.UTF8.GetMaxByteCount(label.Length)];
        BitConverter.TryWriteBytes(input, master);
        int n = Encoding.UTF8.GetBytes(label, input[8..]);
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(input[..(8 + n)], hash);
        // Fold to non-negative int.
        int v = BitConverter.ToInt32(hash);
        return v == int.MinValue ? 0 : Math.Abs(v);
    }
}

public interface ISeedService
{
    long MasterSeed { get; }
    int DeriveStage(string stage);
    int DerivePrimitive(string stage, string primitive);
    Random NewRandom(int seed);
}
