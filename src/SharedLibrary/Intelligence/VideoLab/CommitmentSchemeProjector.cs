using System;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record CommitmentReport(
    string ExpectedCommitment,
    string ActualCommitment,
    bool Bound,
    bool Hiding,
    string Reason);

public static class CommitmentSchemeProjector
{
    private const string Ns = "VL.cog.commit";

    /// <summary>
    /// Hash-based commitment: commit = SHA-256(value || nonce). Verifying a (value, nonce, commit)
    /// triple recomputes the digest. "Bound" = value+nonce reproduce the commitment;
    /// "Hiding" = nonce has at least 16 bytes of entropy material (32 hex chars) so a brute-force
    /// over the value space cannot reverse the commitment without it.
    /// </summary>
    public static CommitmentReport Verify(string value, string nonceHex, string commitmentHex)
    {
        if (value is null) throw new ArgumentNullException(nameof(value));
        if (string.IsNullOrWhiteSpace(nonceHex))
            throw new ArgumentException("nonceHex required.", nameof(nonceHex));
        if (string.IsNullOrWhiteSpace(commitmentHex))
            throw new ArgumentException("commitmentHex required.", nameof(commitmentHex));

        byte[] nonce;
        try { nonce = Convert.FromHexString(nonceHex); }
        catch (FormatException) { throw new ArgumentException("nonceHex must be valid hex.", nameof(nonceHex)); }

        var valBytes = Encoding.UTF8.GetBytes(value);
        var msg = new byte[valBytes.Length + nonce.Length];
        Buffer.BlockCopy(valBytes, 0, msg, 0, valBytes.Length);
        Buffer.BlockCopy(nonce, 0, msg, valBytes.Length, nonce.Length);

        var actual = Convert.ToHexString(SHA256.HashData(msg)).ToLowerInvariant();
        var expected = commitmentHex.ToLowerInvariant();
        var bound = string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
        // Hiding heuristic: nonce length >= 16 bytes; a 128-bit randomiser is the standard floor
        // for hash-based commitments to remain hiding under preimage assumptions.
        var hiding = nonce.Length >= 16;

        var reason = bound
            ? (hiding ? $"{Ns}: bound and hiding" : $"{Ns}: bound but nonce<16B (weak hiding)")
            : $"{Ns}: commitment does not bind (mismatch)";

        return new CommitmentReport(expected, actual, bound, hiding, reason);
    }

    /// <summary>Produce a commitment for tests / producers.</summary>
    public static string Commit(string value, string nonceHex)
    {
        if (value is null) throw new ArgumentNullException(nameof(value));
        if (string.IsNullOrWhiteSpace(nonceHex))
            throw new ArgumentException("nonceHex required.", nameof(nonceHex));
        var nonce = Convert.FromHexString(nonceHex);
        var valBytes = Encoding.UTF8.GetBytes(value);
        var msg = new byte[valBytes.Length + nonce.Length];
        Buffer.BlockCopy(valBytes, 0, msg, 0, valBytes.Length);
        Buffer.BlockCopy(nonce, 0, msg, valBytes.Length, nonce.Length);
        return Convert.ToHexString(SHA256.HashData(msg)).ToLowerInvariant();
    }
}
