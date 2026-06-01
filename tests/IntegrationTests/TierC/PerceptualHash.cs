// Tier-C · Phase C5 — PerceptualHash primitive.
//
// Pure stateless static class — Charter rule #7. Reason-trace namespace
// echoed in every error message — Charter rule #5.
//
// Computes a 64-bit average-hash from an 8×8 P5 (binary) PGM file and
// the Hamming distance between two hashes. Identical algorithm to the
// inline copy inside FiveTier/T07_Placeholder_Probe_Test.cs (Phase C1)
// — extracted here so the C5 content gate can share one source of
// truth without coupling to the operator's untracked FiveTier suite.
//
// Order convention: row-major, MSB = pixel (0,0). A pixel bit is set
// when its 8-bit gray value strictly exceeds the mean of all 64 pixels.

using System.Numerics;
using System.Text;

namespace IntegrationTests.TierC;

public static class PerceptualHash
{
    /// <summary>Reason-trace namespace echoed in every thrown message.</summary>
    public const string Ns = "tierc.content.phash";

    /// <summary>
    /// Compute a 64-bit average-hash from an 8×8 P5 (binary) PGM file.
    /// Throws <see cref="InvalidDataException"/> if the file is not a
    /// well-formed 8×8 maxval=255 binary PGM.
    /// </summary>
    public static ulong AverageHashFromPgm(string pgmPath)
    {
        if (string.IsNullOrWhiteSpace(pgmPath))
            throw new ArgumentException($"[{Ns}.path] pgm path was null or whitespace", nameof(pgmPath));
        if (!File.Exists(pgmPath))
            throw new FileNotFoundException($"[{Ns}.missing] pgm not found: {pgmPath}", pgmPath);

        var bytes = File.ReadAllBytes(pgmPath);
        return AverageHashFromPgmBytes(bytes, pgmPath);
    }

    /// <summary>
    /// Compute the average-hash from an in-memory P5 PGM byte buffer.
    /// Pure function — no I/O — for unit tests that synthesize a PGM.
    /// </summary>
    public static ulong AverageHashFromPgmBytes(byte[] bytes, string sourceLabel = "<bytes>")
    {
        if (bytes is null) throw new ArgumentNullException(nameof(bytes));

        int idx = 0;
        var magic = ReadHeaderToken(bytes, ref idx);
        if (magic != "P5")
            throw new InvalidDataException($"[{Ns}.magic] {sourceLabel} is not a binary PGM (got \"{magic}\")");

        var width  = ParseInt(ReadHeaderToken(bytes, ref idx), sourceLabel, "width");
        var height = ParseInt(ReadHeaderToken(bytes, ref idx), sourceLabel, "height");
        var maxVal = ParseInt(ReadHeaderToken(bytes, ref idx), sourceLabel, "maxval");

        if (width != 8 || height != 8 || maxVal != 255)
            throw new InvalidDataException(
                $"[{Ns}.shape] {sourceLabel} must be 8x8 maxval=255 " +
                $"(got {width}x{height} maxval={maxVal})");

        var pixelStart = idx;
        if (bytes.Length - pixelStart != 64)
            throw new InvalidDataException(
                $"[{Ns}.size] {sourceLabel} pixel block size unexpected " +
                $"({bytes.Length - pixelStart} bytes after header, expected 64)");

        long sum = 0;
        for (int i = 0; i < 64; i++) sum += bytes[pixelStart + i];
        var mean = sum / 64.0;

        ulong hash = 0UL;
        for (int i = 0; i < 64; i++)
        {
            if (bytes[pixelStart + i] > mean)
                hash |= (1UL << (63 - i));
        }
        return hash;
    }

    /// <summary>Hamming distance between two 64-bit hashes (XOR popcount).</summary>
    public static int HammingDistance(ulong a, ulong b) =>
        BitOperations.PopCount(a ^ b);

    // ---- private PGM header parsing -------------------------------------

    private static string ReadHeaderToken(byte[] bytes, ref int idx)
    {
        // Skip whitespace incl. comment lines.
        while (idx < bytes.Length)
        {
            var c = (char)bytes[idx];
            if (c == '#')
            {
                while (idx < bytes.Length && bytes[idx] != (byte)'\n') idx++;
            }
            else if (char.IsWhiteSpace(c))
            {
                idx++;
            }
            else
            {
                break;
            }
        }

        var start = idx;
        while (idx < bytes.Length && !char.IsWhiteSpace((char)bytes[idx]))
            idx++;

        if (start == idx)
            throw new InvalidDataException($"[{Ns}.token] unexpected end of header while reading token");

        var token = Encoding.ASCII.GetString(bytes, start, idx - start);

        // Consume exactly ONE whitespace byte (PGM spec: raster begins
        // immediately after the single whitespace following maxval).
        if (idx < bytes.Length && char.IsWhiteSpace((char)bytes[idx])) idx++;

        return token;
    }

    private static int ParseInt(string token, string sourceLabel, string field)
    {
        if (!int.TryParse(token, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out var v))
        {
            throw new InvalidDataException(
                $"[{Ns}.parse] {sourceLabel} header field {field}=\"{token}\" not an integer");
        }
        return v;
    }
}
