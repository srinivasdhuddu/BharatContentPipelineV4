using System;
using System.Globalization;
using System.Security.Cryptography;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record Aes256GcmEnvelope(
    byte[] Nonce,
    byte[] Ciphertext,
    byte[] Tag,
    int AssociatedDataLength,
    string Reason);

public sealed record Aes256GcmDecryptionReport(
    byte[] Plaintext,
    int PlaintextLength,
    string Reason);

public static class Aes256GcmProjector
{
    private const string Ns = "VL.cog.aesgcm";
    public const int KeyBytes = 32;
    public const int NonceBytes = 12; // NIST SP 800-38D recommends 96-bit nonces.
    public const int TagBytes = 16;

    /// <summary>AES-256 in Galois/Counter Mode (NIST SP 800-38D). Authenticated
    /// encryption with associated data (AEAD): produces ciphertext + 128-bit
    /// authentication tag. Caller MUST supply a unique nonce per (key, message)
    /// pair; nonce reuse breaks confidentiality and integrity.</summary>
    public static Aes256GcmEnvelope Encrypt(
        byte[] key,
        byte[] nonce,
        byte[] plaintext,
        byte[]? associatedData = null)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        if (nonce is null) throw new ArgumentNullException(nameof(nonce));
        if (plaintext is null) throw new ArgumentNullException(nameof(plaintext));
        if (key.Length != KeyBytes)
            throw new ArgumentException($"key must be {KeyBytes} bytes", nameof(key));
        if (nonce.Length != NonceBytes)
            throw new ArgumentException($"nonce must be {NonceBytes} bytes", nameof(nonce));

        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[TagBytes];
        using var gcm = new AesGcm(key, TagBytes);
        gcm.Encrypt(nonce, plaintext, ciphertext, tag, associatedData);

        int adLen = associatedData?.Length ?? 0;
        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0} encrypt: ptLen={1}, adLen={2}, ctLen={3}",
            Ns, plaintext.Length, adLen, ciphertext.Length);
        return new Aes256GcmEnvelope(nonce, ciphertext, tag, adLen, reason);
    }

    /// <summary>Decrypts and verifies an AES-256-GCM envelope. Throws
    /// <see cref="System.Security.Cryptography.AuthenticationTagMismatchException"/>
    /// if the tag does not match (modified ciphertext or wrong key/AD).</summary>
    public static Aes256GcmDecryptionReport Decrypt(
        byte[] key,
        Aes256GcmEnvelope envelope,
        byte[]? associatedData = null)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        if (envelope is null) throw new ArgumentNullException(nameof(envelope));
        if (key.Length != KeyBytes)
            throw new ArgumentException($"key must be {KeyBytes} bytes", nameof(key));

        var plaintext = new byte[envelope.Ciphertext.Length];
        using var gcm = new AesGcm(key, TagBytes);
        gcm.Decrypt(envelope.Nonce, envelope.Ciphertext, envelope.Tag, plaintext, associatedData);
        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0} decrypt: ctLen={1}, ptLen={2}",
            Ns, envelope.Ciphertext.Length, plaintext.Length);
        return new Aes256GcmDecryptionReport(plaintext, plaintext.Length, reason);
    }
}
