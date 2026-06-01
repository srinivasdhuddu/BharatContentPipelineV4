// Bharat Cinema OS - Phase D5.3 - PcmToleranceReport / PcmTolerance.
//
// Sample-by-sample comparison primitive for 16-bit signed little-
// endian mono PCM byte streams. Used by the D5.3 native STK bridge
// to assert that the C++ implementation (stk::Plucked,
// stk::BandedWG, stk::Mridangam) is byte-tolerant within a frozen
// threshold against the C# reference kernels (D5.1, D5.2).
//
// Pure-static, deterministic, no allocations on the hot loop
// beyond what's required to materialise the report.
//
// Reason-trace Ns = "rcos.bse.native.pcm-tolerance".

namespace SharedLibrary.Intelligence.Bse.Native.V1;

using System;
using System.Buffers.Binary;
using SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Frozen byte-tolerance report between two PCM streams of identical
/// length (in 16-bit signed little-endian mono samples).
/// </summary>
public sealed record PcmToleranceReport(
    int    SampleCount,
    int    MaxAbsDeltaInt16,
    double MeanAbsDeltaDouble,
    double MismatchRatio,
    string ReferenceHashBlake2b,
    string CandidateHashBlake2b);

public static class PcmTolerance
{
    public const string Ns = "rcos.bse.native.pcm-tolerance";

    /// <summary>
    /// Compare two 16-bit signed LE mono PCM byte arrays. Throws
    /// <see cref="InvalidOperationException"/> with namespaced
    /// reason on null / odd-length / length-mismatch inputs.
    /// </summary>
    public static PcmToleranceReport Compare(byte[] reference, byte[] candidate)
    {
        if (reference is null)
            throw new InvalidOperationException($"{Ns}|reference-null");
        if (candidate is null)
            throw new InvalidOperationException($"{Ns}|candidate-null");
        if ((reference.Length & 1) != 0)
            throw new InvalidOperationException($"{Ns}|reference-odd-length|{reference.Length}");
        if ((candidate.Length & 1) != 0)
            throw new InvalidOperationException($"{Ns}|candidate-odd-length|{candidate.Length}");
        if (reference.Length != candidate.Length)
            throw new InvalidOperationException(
                $"{Ns}|length-mismatch|ref={reference.Length}|cand={candidate.Length}");

        int sampleCount = reference.Length / 2;
        int maxAbsDelta = 0;
        long sumAbsDelta = 0;
        int mismatchCount = 0;

        for (int i = 0; i < sampleCount; i++)
        {
            short rs = BinaryPrimitives.ReadInt16LittleEndian(reference.AsSpan(i * 2, 2));
            short cs = BinaryPrimitives.ReadInt16LittleEndian(candidate.AsSpan(i * 2, 2));
            int d = Math.Abs((int)rs - (int)cs);
            if (d > 0) mismatchCount++;
            if (d > maxAbsDelta) maxAbsDelta = d;
            sumAbsDelta += d;
        }

        double meanAbs       = sampleCount == 0 ? 0.0 : (double)sumAbsDelta / sampleCount;
        double mismatchRatio = sampleCount == 0 ? 0.0 : (double)mismatchCount / sampleCount;

        var refHash  = Convert.ToHexString(Blake2bHash.Hash(reference, 32).Digest);
        var candHash = Convert.ToHexString(Blake2bHash.Hash(candidate, 32).Digest);

        return new PcmToleranceReport(
            SampleCount:          sampleCount,
            MaxAbsDeltaInt16:     maxAbsDelta,
            MeanAbsDeltaDouble:   meanAbs,
            MismatchRatio:        mismatchRatio,
            ReferenceHashBlake2b: refHash,
            CandidateHashBlake2b: candHash);
    }

    /// <summary>
    /// Frozen-threshold guard. Returns true iff every metric in the
    /// report sits at or below the supplied bound.
    /// </summary>
    public static bool IsWithin(
        PcmToleranceReport report,
        int    maxAbsDeltaInt16,
        double maxMeanAbsDelta,
        double maxMismatchRatio)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (report.MaxAbsDeltaInt16   > maxAbsDeltaInt16) return false;
        if (report.MeanAbsDeltaDouble > maxMeanAbsDelta)  return false;
        if (report.MismatchRatio      > maxMismatchRatio) return false;
        return true;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
