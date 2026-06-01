using System;
using System.Globalization;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record HammingEncoded(byte[] Codeword, int K, int N, string Reason);

public sealed record HammingDecoded(
    byte[] Data,
    int Syndrome,
    int CorrectedBitIndex, // -1 if no correction
    bool HadError,
    string Reason);

public static class HammingCode_7_4
{
    private const string Ns = "VL.cog.hamming74";
    public const int K = 4;
    public const int N = 7;

    // Standard (7,4) Hamming code (CLRS / Hamming 1950).
    // Layout uses bit positions 1..7 (1-indexed): positions 1,2,4 are parity p1,p2,p4;
    // positions 3,5,6,7 hold data bits d1,d2,d3,d4.
    //   p1 = d1 XOR d2 XOR d4   (positions 3,5,7)
    //   p2 = d1 XOR d3 XOR d4   (positions 3,6,7)
    //   p4 = d2 XOR d3 XOR d4   (positions 5,6,7)
    // Syndrome s = p1' p2' p4' is the bit-position (1..7) of any single-bit error;
    // s = 0 indicates no error. Single-error correcting, double-error detecting.

    /// <summary>Encodes a 4-bit data nibble (LSB = d1) into a 7-bit codeword.</summary>
    public static HammingEncoded Encode4(int dataNibble)
    {
        if ((dataNibble & ~0xF) != 0)
            throw new ArgumentOutOfRangeException(nameof(dataNibble), "must be 0..15");

        int d1 = (dataNibble >> 0) & 1;
        int d2 = (dataNibble >> 1) & 1;
        int d3 = (dataNibble >> 2) & 1;
        int d4 = (dataNibble >> 3) & 1;

        int p1 = d1 ^ d2 ^ d4;
        int p2 = d1 ^ d3 ^ d4;
        int p4 = d2 ^ d3 ^ d4;

        // Codeword bytes: index 0..6 maps to position 1..7.
        var cw = new byte[7];
        cw[0] = (byte)p1;
        cw[1] = (byte)p2;
        cw[2] = (byte)d1;
        cw[3] = (byte)p4;
        cw[4] = (byte)d2;
        cw[5] = (byte)d3;
        cw[6] = (byte)d4;

        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0} encode d=0x{1:X1} -> cw [{2}{3}{4}{5}{6}{7}{8}]",
            Ns, dataNibble, cw[0], cw[1], cw[2], cw[3], cw[4], cw[5], cw[6]);
        return new HammingEncoded(cw, K, N, reason);
    }

    /// <summary>Decodes a 7-bit codeword back to a nibble, correcting any
    /// single-bit error via syndrome decoding.</summary>
    public static HammingDecoded Decode7(byte[] codeword)
    {
        if (codeword is null) throw new ArgumentNullException(nameof(codeword));
        if (codeword.Length != 7)
            throw new ArgumentException("codeword must be 7 bits", nameof(codeword));
        var c = new byte[7];
        for (int i = 0; i < 7; i++)
        {
            byte b = codeword[i];
            if (b > 1) throw new ArgumentOutOfRangeException(nameof(codeword), $"bit[{i}]={b}");
            c[i] = b;
        }

        // s1 = p1 XOR d1 XOR d2 XOR d4 (positions 1,3,5,7)
        // s2 = p2 XOR d1 XOR d3 XOR d4 (positions 2,3,6,7)
        // s4 = p4 XOR d2 XOR d3 XOR d4 (positions 4,5,6,7)
        int s1 = c[0] ^ c[2] ^ c[4] ^ c[6];
        int s2 = c[1] ^ c[2] ^ c[5] ^ c[6];
        int s4 = c[3] ^ c[4] ^ c[5] ^ c[6];
        int syndrome = (s4 << 2) | (s2 << 1) | s1; // bit position 1..7 if non-zero

        int corrected = -1;
        bool hadError = syndrome != 0;
        if (hadError)
        {
            corrected = syndrome - 1; // 0-based array index
            c[corrected] ^= 1;
        }

        int d1 = c[2], d2 = c[4], d3 = c[5], d4 = c[6];
        int nibble = (d4 << 3) | (d3 << 2) | (d2 << 1) | d1;
        var data = new byte[] { (byte)nibble };

        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0} decode synd={1}, corrected={2}, d=0x{3:X1}",
            Ns, syndrome, corrected, nibble);
        return new HammingDecoded(data, syndrome, corrected, hadError, reason);
    }
}
