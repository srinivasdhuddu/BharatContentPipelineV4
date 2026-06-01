using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ChaCha20Result(
    byte[] Output,
    int Length,
    string Reason);

/// <summary>
/// ChaCha20 stream cipher (RFC 8439): 256-bit key, 96-bit nonce, 32-bit
/// initial counter. The state is a 4x4 matrix of 32-bit words; 20 rounds
/// (ten column + ten diagonal quarter-round pairs) followed by add-back
/// produce a 64-byte keystream block. XORing with plaintext (or
/// ciphertext) yields the output. Encryption and decryption share the
/// same routine since XOR is involutory.
/// </summary>
public static class ChaCha20Cipher
{
    private const string Ns = "VL.cog.chacha20";

    public static ChaCha20Result Apply(byte[] data, byte[] key, byte[] nonce, uint counter = 0)
    {
        if (data is null) throw new ArgumentNullException(nameof(data));
        if (key is null) throw new ArgumentNullException(nameof(key));
        if (nonce is null) throw new ArgumentNullException(nameof(nonce));
        if (key.Length != 32) throw new ArgumentException("key must be 32 bytes.", nameof(key));
        if (nonce.Length != 12) throw new ArgumentException("nonce must be 12 bytes.", nameof(nonce));

        var output = new byte[data.Length];
        var block = new byte[64];
        for (int offset = 0; offset < data.Length; offset += 64)
        {
            Block(key, nonce, counter, block);
            int chunk = Math.Min(64, data.Length - offset);
            for (int i = 0; i < chunk; i++) output[offset + i] = (byte)(data[offset + i] ^ block[i]);
            counter++;
        }
        return new ChaCha20Result(output, output.Length, $"{Ns} len={data.Length}");
    }

    private static void Block(byte[] key, byte[] nonce, uint counter, byte[] outBlock)
    {
        // Constants "expand 32-byte k"
        uint[] state =
        {
            0x61707865u, 0x3320646eu, 0x79622d32u, 0x6b206574u,
            ReadU32(key,  0), ReadU32(key,  4), ReadU32(key,  8), ReadU32(key, 12),
            ReadU32(key, 16), ReadU32(key, 20), ReadU32(key, 24), ReadU32(key, 28),
            counter,
            ReadU32(nonce, 0), ReadU32(nonce, 4), ReadU32(nonce, 8)
        };
        var working = (uint[])state.Clone();
        for (int i = 0; i < 10; i++)
        {
            QR(working, 0, 4,  8, 12);
            QR(working, 1, 5,  9, 13);
            QR(working, 2, 6, 10, 14);
            QR(working, 3, 7, 11, 15);
            QR(working, 0, 5, 10, 15);
            QR(working, 1, 6, 11, 12);
            QR(working, 2, 7,  8, 13);
            QR(working, 3, 4,  9, 14);
        }
        for (int i = 0; i < 16; i++)
        {
            uint v = working[i] + state[i];
            outBlock[i * 4 + 0] = (byte)(v & 0xFF);
            outBlock[i * 4 + 1] = (byte)((v >> 8) & 0xFF);
            outBlock[i * 4 + 2] = (byte)((v >> 16) & 0xFF);
            outBlock[i * 4 + 3] = (byte)((v >> 24) & 0xFF);
        }
    }

    private static void QR(uint[] s, int a, int b, int c, int d)
    {
        s[a] += s[b]; s[d] = RotL(s[d] ^ s[a], 16);
        s[c] += s[d]; s[b] = RotL(s[b] ^ s[c], 12);
        s[a] += s[b]; s[d] = RotL(s[d] ^ s[a],  8);
        s[c] += s[d]; s[b] = RotL(s[b] ^ s[c],  7);
    }

    private static uint RotL(uint x, int n) => (x << n) | (x >> (32 - n));

    private static uint ReadU32(byte[] b, int o) =>
        (uint)b[o] | (uint)b[o + 1] << 8 | (uint)b[o + 2] << 16 | (uint)b[o + 3] << 24;
}
