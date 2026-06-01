using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record GolayDecodeResult(
    int[] CorrectedCodeword,
    int ErrorsCorrected,
    bool DecodingSuccess,
    string Reason);

/// <summary>
/// Decoder for the binary Golay code G_23 = (23, 12, 7), a perfect
/// triple-error-correcting linear code with generator polynomial
///   g(x) = x^11 + x^9 + x^7 + x^6 + x^5 + x + 1   (binary 0xAE3).
/// Encoding (non-systematic) is c(x) = m(x) * g(x). Decoding here uses
/// brute-force search over error patterns of Hamming weight &lt;= 3
/// (2048 candidates) and selects the unique one yielding a syndrome of
/// zero. Decoding succeeds for any received word within the code's
/// covering radius (3).
/// </summary>
public static class GolayCode23Decoder
{
    private const string Ns = "VL.cog.golay";
    private const uint G = 0xAE3; // generator polynomial bits

    public static int[] Encode(int[] message)
    {
        if (message is null) throw new ArgumentNullException(nameof(message));
        if (message.Length != 12) throw new ArgumentException("message must be 12 bits.", nameof(message));
        // c(x) = m(x) * g(x). Use direct polynomial multiply over GF(2).
        ulong m = 0;
        for (int i = 0; i < 12; i++) { if (message[i] != 0 && message[i] != 1) throw new ArgumentOutOfRangeException(nameof(message)); m |= ((ulong)message[i]) << i; }
        ulong c = 0;
        for (int i = 0; i < 12; i++) if (((m >> i) & 1) != 0) c ^= ((ulong)G) << i;
        var bits = new int[23];
        for (int i = 0; i < 23; i++) bits[i] = (int)((c >> i) & 1);
        return bits;
    }

    public static GolayDecodeResult Decode(int[] received)
    {
        if (received is null) throw new ArgumentNullException(nameof(received));
        if (received.Length != 23) throw new ArgumentException("received must be 23 bits.", nameof(received));

        ulong r = 0;
        for (int i = 0; i < 23; i++)
        {
            if (received[i] != 0 && received[i] != 1) throw new ArgumentOutOfRangeException(nameof(received));
            r |= ((ulong)received[i]) << i;
        }

        // Brute-force search for e of weight <= 3 with (r ^ e) mod G == 0.
        for (int w = 0; w <= 3; w++)
        {
            // Enumerate all 23-bit patterns of weight exactly w via index combinations.
            if (TryWeight(w, r, out ulong eFound))
            {
                ulong corrected = r ^ eFound;
                var bits = new int[23];
                for (int i = 0; i < 23; i++) bits[i] = (int)((corrected >> i) & 1);
                return new GolayDecodeResult(bits, w, true, $"{Ns} corrected weight={w}");
            }
        }
        // Should not happen for any received word: covering radius is 3.
        return new GolayDecodeResult(received, -1, false, $"{Ns} decoding failed (received outside covering radius)");
    }

    private static bool ModGZero(ulong codeword)
    {
        ulong rem = codeword;
        for (int bit = 22; bit >= 11; bit--)
            if (((rem >> bit) & 1) != 0) rem ^= ((ulong)G) << (bit - 11);
        return rem == 0;
    }

    private static bool TryWeight(int w, ulong r, out ulong eFound)
    {
        eFound = 0;
        if (w == 0) return ModGZero(r);
        var idx = new int[w];
        for (int i = 0; i < w; i++) idx[i] = i;
        while (true)
        {
            ulong e = 0;
            for (int i = 0; i < w; i++) e |= 1UL << idx[i];
            if (ModGZero(r ^ e)) { eFound = e; return true; }
            // increment combination
            int p = w - 1;
            while (p >= 0 && idx[p] == 23 - w + p) p--;
            if (p < 0) return false;
            idx[p]++;
            for (int q = p + 1; q < w; q++) idx[q] = idx[q - 1] + 1;
        }
    }
}
