using System;
using System.Globalization;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record Crc32Report(uint Value, string HexBigEndian, int InputLength, string Reason);

public static class Crc32Projector
{
    private const string Ns = "VL.cog.crc32";

    // IEEE 802.3 CRC-32 (also used by ZIP, gzip, PNG):
    //   poly = 0xEDB88320 (reflected form of 0x04C11DB7)
    //   init = 0xFFFFFFFF
    //   refin = true, refout = true
    //   xorout = 0xFFFFFFFF
    private static readonly uint[] Table = BuildTable(0xEDB88320u);

    private static uint[] BuildTable(uint poly)
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? (c >> 1) ^ poly : c >> 1;
            t[i] = c;
        }
        return t;
    }

    /// <summary>Computes IEEE 802.3 CRC-32 over the byte sequence.</summary>
    public static Crc32Report Compute(ReadOnlySpan<byte> input)
    {
        uint crc = 0xFFFFFFFFu;
        for (int i = 0; i < input.Length; i++)
            crc = Table[(crc ^ input[i]) & 0xFFu] ^ (crc >> 8);
        crc ^= 0xFFFFFFFFu;
        string hex = crc.ToString("x8", CultureInfo.InvariantCulture);
        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0} len={1}, crc=0x{2}", Ns, input.Length, hex);
        return new Crc32Report(crc, hex, input.Length, reason);
    }

    public static Crc32Report Compute(byte[] input)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        return Compute((ReadOnlySpan<byte>)input);
    }
}
