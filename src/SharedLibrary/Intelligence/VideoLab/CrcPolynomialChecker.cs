using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record CrcCheckResult(
    uint Remainder,
    bool IsValid,
    string Reason);

/// <summary>
/// Cyclic Redundancy Check (CRC) computation and validation over GF(2)
/// for an arbitrary generator polynomial of degree n &lt;= 32. The message
/// is treated as a bit stream (MSB first) and divided modulo the
/// generator; the resulting n-bit remainder is the CRC. A codeword
/// (message followed by CRC) is valid iff its full division remainder is
/// zero. Polynomial is supplied with implicit leading 1 (i.e. the
/// argument carries only the lower-degree coefficients) and explicit
/// degree.
/// </summary>
public static class CrcPolynomialChecker
{
    private const string Ns = "VL.cog.crc";

    public static uint Compute(byte[] data, uint polynomial, int degree)
    {
        if (data is null) throw new ArgumentNullException(nameof(data));
        if (degree <= 0 || degree > 32) throw new ArgumentOutOfRangeException(nameof(degree));

        ulong reg = 0;
        ulong topBit = 1UL << degree;
        ulong mask = topBit - 1;
        // Append degree zero bits to the data (standard CRC formulation).
        int totalBits = data.Length * 8 + degree;
        for (int i = 0; i < totalBits; i++)
        {
            int bit;
            if (i < data.Length * 8)
            {
                int byteIdx = i / 8;
                int bitIdx = 7 - (i % 8);
                bit = (data[byteIdx] >> bitIdx) & 1;
            }
            else bit = 0;
            reg = (reg << 1) | (uint)bit;
            if ((reg & topBit) != 0) reg ^= topBit | polynomial;
        }
        return (uint)(reg & mask);
    }

    public static CrcCheckResult Validate(byte[] codeword, uint polynomial, int degree, uint expectedCrc)
    {
        if (codeword is null) throw new ArgumentNullException(nameof(codeword));
        uint actual = Compute(codeword, polynomial, degree);
        bool ok = actual == expectedCrc;
        return new CrcCheckResult(actual, ok, $"{Ns} deg={degree}, poly=0x{polynomial:X}, actual=0x{actual:X}, expected=0x{expectedCrc:X}, ok={ok}");
    }
}
