using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record HmacSha256Report(
    byte[] Mac,
    string MacHex,
    int KeyLength,
    int MessageLength,
    string Reason);

public static class HmacSha256Projector
{
    private const string Ns = "VL.cog.hmac256";

    /// <summary>HMAC-SHA-256 (RFC 2104):
    /// HMAC(K, m) = H((K' XOR opad) || H((K' XOR ipad) || m)),
    /// where K' = H(K) if |K|>B else K right-padded with zeros to B=64 bytes.
    /// Provides an existentially unforgeable MAC under the assumption that the
    /// underlying compression function is a PRF. Uses a constant-time comparison
    /// helper for caller-side verification.</summary>
    public static HmacSha256Report Compute(byte[] key, byte[] message)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        if (message is null) throw new ArgumentNullException(nameof(message));
        var mac = HMACSHA256.HashData(key, message);
        string hex = Convert.ToHexString(mac).ToLowerInvariant();
        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0} keyLen={1}, msgLen={2}, mac={3}",
            Ns, key.Length, message.Length, hex);
        return new HmacSha256Report(mac, hex, key.Length, message.Length, reason);
    }

    public static HmacSha256Report ComputeUtf8(string key, string message)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        if (message is null) throw new ArgumentNullException(nameof(message));
        return Compute(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(message));
    }

    /// <summary>Constant-time comparison of two byte sequences.</summary>
    public static bool Verify(byte[] expectedMac, byte[] candidateMac)
    {
        if (expectedMac is null) throw new ArgumentNullException(nameof(expectedMac));
        if (candidateMac is null) throw new ArgumentNullException(nameof(candidateMac));
        return CryptographicOperations.FixedTimeEquals(expectedMac, candidateMac);
    }
}
