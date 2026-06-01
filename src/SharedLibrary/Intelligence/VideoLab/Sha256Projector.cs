using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record Sha256Report(
    byte[] Digest,
    string DigestHex,
    int InputLength,
    string Reason);

public static class Sha256Projector
{
    private const string Ns = "VL.cog.sha256";

    /// <summary>SHA-256 (NIST FIPS 180-4): 64-round Merkle-Damgard hash with
    /// 512-bit blocks producing a 256-bit digest. Stateless wrapper around the
    /// platform implementation.</summary>
    public static Sha256Report Hash(byte[] input)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        var digest = SHA256.HashData(input);
        string hex = Convert.ToHexString(digest).ToLowerInvariant();
        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0} len={1}, digest={2}", Ns, input.Length, hex);
        return new Sha256Report(digest, hex, input.Length, reason);
    }

    public static Sha256Report HashUtf8(string input)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        return Hash(Encoding.UTF8.GetBytes(input));
    }
}
