using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class ChaCha20CipherTests
{
    private static readonly byte[] Key = new byte[32];
    private static readonly byte[] Nonce = new byte[12];

    [Fact]
    public void Apply_EncryptDecrypt_Roundtrip()
    {
        for (int i = 0; i < 32; i++) Key[i] = (byte)i;
        var plaintext = System.Text.Encoding.UTF8.GetBytes("The quick brown fox jumps over the lazy dog");
        var ct = ChaCha20Cipher.Apply(plaintext, Key, Nonce).Output;
        var pt = ChaCha20Cipher.Apply(ct, Key, Nonce).Output;
        Assert.Equal(plaintext, pt);
    }

    [Fact]
    public void Apply_DifferentNonce_DifferentCiphertext()
    {
        var pt = new byte[64];
        var n1 = new byte[12];
        var n2 = new byte[12]; n2[0] = 1;
        var ct1 = ChaCha20Cipher.Apply(pt, Key, n1).Output;
        var ct2 = ChaCha20Cipher.Apply(pt, Key, n2).Output;
        Assert.NotEqual(BitConverter.ToString(ct1), BitConverter.ToString(ct2));
    }

    [Fact]
    public void Apply_LongData_Handled()
    {
        var pt = new byte[200];
        var ct = ChaCha20Cipher.Apply(pt, Key, Nonce).Output;
        var rt = ChaCha20Cipher.Apply(ct, Key, Nonce).Output;
        Assert.Equal(pt, rt);
    }

    [Fact]
    public void Apply_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => ChaCha20Cipher.Apply(null!, Key, Nonce));
        Assert.Throws<ArgumentNullException>(() => ChaCha20Cipher.Apply(Array.Empty<byte>(), null!, Nonce));
        Assert.Throws<ArgumentNullException>(() => ChaCha20Cipher.Apply(Array.Empty<byte>(), Key, null!));
        Assert.Throws<ArgumentException>(() => ChaCha20Cipher.Apply(Array.Empty<byte>(), new byte[31], Nonce));
        Assert.Throws<ArgumentException>(() => ChaCha20Cipher.Apply(Array.Empty<byte>(), Key, new byte[11]));
    }
}
