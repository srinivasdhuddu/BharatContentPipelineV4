using System;
using System.Security.Cryptography;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class Aes256GcmProjectorTests
{
    private static byte[] DeterministicBytes(int len, byte seed)
    {
        var b = new byte[len];
        for (int i = 0; i < len; i++) b[i] = (byte)(seed + i);
        return b;
    }

    [Fact]
    public void Roundtrip_PlaintextRecovered()
    {
        var key = DeterministicBytes(32, 1);
        var nonce = DeterministicBytes(12, 2);
        var pt = Encoding.UTF8.GetBytes("BNOS cognitive video lab confidential");
        var ad = Encoding.UTF8.GetBytes("envelope-v1");

        var env = Aes256GcmProjector.Encrypt(key, nonce, pt, ad);
        var dec = Aes256GcmProjector.Decrypt(key, env, ad);
        Assert.Equal(pt, dec.Plaintext);
        Assert.Equal(16, env.Tag.Length);
    }

    [Fact]
    public void TamperedCiphertext_AuthenticationFails()
    {
        var key = DeterministicBytes(32, 1);
        var nonce = DeterministicBytes(12, 2);
        var pt = Encoding.UTF8.GetBytes("abc");
        var env = Aes256GcmProjector.Encrypt(key, nonce, pt);

        var bad = (byte[])env.Ciphertext.Clone();
        bad[0] ^= 0x01;
        var tampered = new Aes256GcmEnvelope(env.Nonce, bad, env.Tag, env.AssociatedDataLength, env.Reason);
        Assert.Throws<AuthenticationTagMismatchException>(() => Aes256GcmProjector.Decrypt(key, tampered));
    }

    [Fact]
    public void WrongAssociatedData_AuthenticationFails()
    {
        var key = DeterministicBytes(32, 3);
        var nonce = DeterministicBytes(12, 4);
        var pt = Encoding.UTF8.GetBytes("hello");
        var env = Aes256GcmProjector.Encrypt(key, nonce, pt, Encoding.UTF8.GetBytes("ad-A"));
        Assert.Throws<AuthenticationTagMismatchException>(
            () => Aes256GcmProjector.Decrypt(key, env, Encoding.UTF8.GetBytes("ad-B")));
    }

    [Fact]
    public void Validates_KeyAndNonceSizes()
    {
        Assert.Throws<ArgumentException>(() =>
            Aes256GcmProjector.Encrypt(new byte[16], new byte[12], Array.Empty<byte>()));
        Assert.Throws<ArgumentException>(() =>
            Aes256GcmProjector.Encrypt(new byte[32], new byte[8], Array.Empty<byte>()));
    }
}
