using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record Blake2bResult(
    byte[] Digest,
    int DigestBytes,
    string Reason);

/// <summary>
/// Reference implementation of the BLAKE2b hash (RFC 7693). Produces a
/// digest of 1..64 bytes from arbitrary input. The compression function
/// uses the BLAKE2b G-function on a 16-word state with 12 rounds and a
/// per-round permutation Sigma. Output length is folded into the
/// parameter block (IV[0] XOR with 0x01010000 XOR ll).
/// </summary>
public static class Blake2bHash
{
    private const string Ns = "VL.cog.blake2b";

    private static readonly ulong[] IV =
    {
        0x6A09E667F3BCC908UL, 0xBB67AE8584CAA73BUL, 0x3C6EF372FE94F82BUL, 0xA54FF53A5F1D36F1UL,
        0x510E527FADE682D1UL, 0x9B05688C2B3E6C1FUL, 0x1F83D9ABFB41BD6BUL, 0x5BE0CD19137E2179UL
    };

    private static readonly int[,] Sigma =
    {
        { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9,10,11,12,13,14,15},
        {14,10, 4, 8, 9,15,13, 6, 1,12, 0, 2,11, 7, 5, 3},
        {11, 8,12, 0, 5, 2,15,13,10,14, 3, 6, 7, 1, 9, 4},
        { 7, 9, 3, 1,13,12,11,14, 2, 6, 5,10, 4, 0,15, 8},
        { 9, 0, 5, 7, 2, 4,10,15,14, 1,11,12, 6, 8, 3,13},
        { 2,12, 6,10, 0,11, 8, 3, 4,13, 7, 5,15,14, 1, 9},
        {12, 5, 1,15,14,13, 4,10, 0, 7, 6, 3, 9, 2, 8,11},
        {13,11, 7,14,12, 1, 3, 9, 5, 0,15, 4, 8, 6, 2,10},
        { 6,15,14, 9,11, 3, 0, 8,12, 2,13, 7, 1, 4,10, 5},
        {10, 2, 8, 4, 7, 6, 1, 5,15,11, 9,14, 3,12,13, 0},
        { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9,10,11,12,13,14,15},
        {14,10, 4, 8, 9,15,13, 6, 1,12, 0, 2,11, 7, 5, 3}
    };

    public static Blake2bResult Hash(byte[] data, int digestBytes = 64)
    {
        if (data is null) throw new ArgumentNullException(nameof(data));
        if (digestBytes < 1 || digestBytes > 64) throw new ArgumentOutOfRangeException(nameof(digestBytes));

        var h = new ulong[8];
        for (int i = 0; i < 8; i++) h[i] = IV[i];
        h[0] ^= 0x01010000UL ^ (uint)digestBytes;

        ulong tCounter = 0;
        int offset = 0;
        // Process all but the final block.
        while (data.Length - offset > 128)
        {
            tCounter += 128;
            Compress(h, data, offset, tCounter, finalBlock: false);
            offset += 128;
        }
        // Final block (may be empty).
        int remaining = data.Length - offset;
        var finalBlock = new byte[128];
        if (remaining > 0) Buffer.BlockCopy(data, offset, finalBlock, 0, remaining);
        tCounter += (ulong)remaining;
        Compress(h, finalBlock, 0, tCounter, finalBlock: true);

        var digest = new byte[digestBytes];
        for (int i = 0; i < digestBytes; i++)
            digest[i] = (byte)((h[i / 8] >> (8 * (i % 8))) & 0xFF);
        return new Blake2bResult(digest, digestBytes, $"{Ns} bytes={digestBytes}, len={data.Length}");
    }

    private static void Compress(ulong[] h, byte[] block, int blockOffset, ulong t, bool finalBlock)
    {
        var v = new ulong[16];
        for (int i = 0; i < 8; i++) { v[i] = h[i]; v[i + 8] = IV[i]; }
        v[12] ^= t;
        // High 64 bits of counter assumed zero for reasonable inputs.
        if (finalBlock) v[14] ^= 0xFFFFFFFFFFFFFFFFUL;

        var m = new ulong[16];
        for (int i = 0; i < 16; i++)
        {
            int o = blockOffset + i * 8;
            m[i] = (ulong)block[o]
                 | (ulong)block[o + 1] << 8
                 | (ulong)block[o + 2] << 16
                 | (ulong)block[o + 3] << 24
                 | (ulong)block[o + 4] << 32
                 | (ulong)block[o + 5] << 40
                 | (ulong)block[o + 6] << 48
                 | (ulong)block[o + 7] << 56;
        }

        for (int r = 0; r < 12; r++)
        {
            G(v, 0, 4,  8, 12, m[Sigma[r, 0]], m[Sigma[r, 1]]);
            G(v, 1, 5,  9, 13, m[Sigma[r, 2]], m[Sigma[r, 3]]);
            G(v, 2, 6, 10, 14, m[Sigma[r, 4]], m[Sigma[r, 5]]);
            G(v, 3, 7, 11, 15, m[Sigma[r, 6]], m[Sigma[r, 7]]);
            G(v, 0, 5, 10, 15, m[Sigma[r, 8]], m[Sigma[r, 9]]);
            G(v, 1, 6, 11, 12, m[Sigma[r,10]], m[Sigma[r,11]]);
            G(v, 2, 7,  8, 13, m[Sigma[r,12]], m[Sigma[r,13]]);
            G(v, 3, 4,  9, 14, m[Sigma[r,14]], m[Sigma[r,15]]);
        }

        for (int i = 0; i < 8; i++) h[i] ^= v[i] ^ v[i + 8];
    }

    private static void G(ulong[] v, int a, int b, int c, int d, ulong x, ulong y)
    {
        v[a] = v[a] + v[b] + x;
        v[d] = RotR(v[d] ^ v[a], 32);
        v[c] = v[c] + v[d];
        v[b] = RotR(v[b] ^ v[c], 24);
        v[a] = v[a] + v[b] + y;
        v[d] = RotR(v[d] ^ v[a], 16);
        v[c] = v[c] + v[d];
        v[b] = RotR(v[b] ^ v[c], 63);
    }

    private static ulong RotR(ulong x, int n) => (x >> n) | (x << (64 - n));
}
