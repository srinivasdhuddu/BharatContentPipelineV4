// Bharat Cinema OS · Stage-1 Development · E0.5.S6 — Mp4 content hash.

using System;
using System.IO;
using System.Security.Cryptography;

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// SHA-256 hex digest of an mp4 (or any file) — binds a signed
/// receipt to the exact bytes it certifies. Any single-bit change
/// in the mp4 changes this hex and therefore invalidates the
/// receipt's signature.
/// </summary>
public static class Mp4ContentHash
{
    public const string Ns = "cinema.dev.selfcert.mp4hash";

    public static string ComputeSha256Hex(string filePath)
    {
        ArgumentNullException.ThrowIfNull(filePath);
        using var stream = File.OpenRead(filePath);
        using var sha = SHA256.Create();
        var digest = sha.ComputeHash(stream);
        return Convert.ToHexString(digest);
    }

    public static string ComputeSha256Hex(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        var digest = SHA256.HashData(bytes);
        return Convert.ToHexString(digest);
    }
}
