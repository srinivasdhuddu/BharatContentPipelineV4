// Phase A1 — Deterministic placeholder frame.
//
// When Blender is not available on PATH, BlenderRunner falls back to a
// procedurally generated PGM (Netpbm grayscale) frame seeded by the
// signed script hash. Byte-deterministic for a given (scriptHash, jobId,
// width, height) triple. Variance is non-zero (we drive a xorshift LCG
// off the hash) so the gate test can prove "real bytes, not zeros".
//
// PGM is chosen over PNG to keep zero new dependencies. The artefact
// signer hashes the bytes regardless of format — the frame file is just
// "bytes the runner produced", and `RenderedArtifact.Status` honestly
// declares whether those bytes came from `bpy` or from this fallback.

using System;
using System.Globalization;
using System.IO;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Bpy.V1;

public static class DeterministicPlaceholderFrame
{
    public const string Ns = "cinema.rcos.runtime.bpy.placeholder";

    /// <summary>
    /// Build a width x height PGM (P5, 8-bit gray) seeded deterministically
    /// from (scriptHashHex, jobId). Returns the full file bytes (header+pixels).
    /// </summary>
    public static byte[] Build(string scriptHashHex, string jobId, int width, int height)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
        if (string.IsNullOrWhiteSpace(scriptHashHex)) throw new ArgumentException($"{Ns}:script-hash-empty", nameof(scriptHashHex));
        if (string.IsNullOrWhiteSpace(jobId)) throw new ArgumentException($"{Ns}:job-id-empty", nameof(jobId));

        // Derive a 64-bit seed from Blake2b(scriptHash|jobId|w|h) so any
        // change to the inputs produces a completely different texture.
        var seedSource = Encoding.UTF8.GetBytes(
            $"{Ns}:{scriptHashHex}|{jobId}|{width}|{height}");
        var seedDigest = Blake2bHash.Hash(seedSource, 32).Digest;
        ulong state = BitConverter.ToUInt64(seedDigest, 0);
        if (state == 0UL) state = 0x9E3779B97F4A7C15UL; // golden ratio nudge — xorshift cannot start at 0.

        using var ms = new MemoryStream();
        var header = $"P5\n{width.ToString(CultureInfo.InvariantCulture)} {height.ToString(CultureInfo.InvariantCulture)}\n255\n";
        var headerBytes = Encoding.ASCII.GetBytes(header);
        ms.Write(headerBytes, 0, headerBytes.Length);

        long pixelCount = (long)width * height;
        var row = new byte[width];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                // xorshift64 — deterministic, non-zero variance.
                state ^= state << 13;
                state ^= state >> 7;
                state ^= state << 17;
                // Mix a gentle gradient so a frame is visibly an image, not noise alone.
                int gradient = (x * 127 / Math.Max(1, width - 1)) + (y * 64 / Math.Max(1, height - 1));
                int v = (int)(state & 0xFFUL);
                v = (v + gradient) & 0xFF;
                row[x] = (byte)v;
            }
            ms.Write(row, 0, row.Length);
        }
        _ = pixelCount; // documented count, kept honest in name.
        return ms.ToArray();
    }
}
