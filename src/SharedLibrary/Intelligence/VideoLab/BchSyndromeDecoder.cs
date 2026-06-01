using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record BchDecodeResult(
    int[] CorrectedCodeword,
    int ErrorsCorrected,
    bool DecodingSuccess,
    string Reason);

/// <summary>
/// Single-error-correcting BCH decoder for binary Hamming-style codes
/// over GF(2). Computes the syndrome S = H r^T, locates the bit at the
/// position whose binary expansion equals S, and flips it. With the
/// classic (n=2^m - 1, k=n-m) Hamming/BCH code this corrects any
/// single-bit error and detects no other patterns.
/// </summary>
public static class BchSyndromeDecoder
{
    private const string Ns = "VL.cog.bch";

    public static BchDecodeResult DecodeHamming(int[] received, int m)
    {
        if (received is null) throw new ArgumentNullException(nameof(received));
        if (m < 2 || m > 16) throw new ArgumentOutOfRangeException(nameof(m));
        int n = (1 << m) - 1;
        if (received.Length != n) throw new ArgumentException($"received length must be {n}.", nameof(received));
        for (int i = 0; i < n; i++) if (received[i] != 0 && received[i] != 1) throw new ArgumentOutOfRangeException(nameof(received), "binary entries required.");

        // Syndrome: XOR of column indices (1..n) where received bit is 1.
        int s = 0;
        for (int i = 0; i < n; i++) if (received[i] == 1) s ^= (i + 1);

        var corrected = new int[n];
        Array.Copy(received, corrected, n);
        int errors = 0;
        if (s != 0)
        {
            int idx = s - 1;
            corrected[idx] ^= 1;
            errors = 1;
        }
        return new BchDecodeResult(corrected, errors, true, $"{Ns} m={m}, n={n}, syndrome=0x{s:X}, errors={errors}");
    }
}
