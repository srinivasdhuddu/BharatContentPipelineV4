// Bharat Cinema OS · E6.A2 — Asset content hash.
//
// Pure-static SHA-256 hex digest of asset bytes. The asset library
// reuses by CONTENT, not by name/path — so two assets with identical
// bytes always resolve to the same registry row, and two assets with
// different bytes can never silently collide.

using System;
using System.IO;
using System.Security.Cryptography;

namespace SharedLibrary.Intelligence.Assets.V2.Dedup;

/// <summary>
/// SHA-256 hex (UPPERCASE) digest of asset bytes. Mirrors
/// <c>Mp4ContentHash</c> from the Self-Cert spine so the asset
/// library and receipt layer use the same hash shape end-to-end.
/// </summary>
public static class AssetContentHash
{
    public const string Ns = "cinema.assets.real.dedup.hash";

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
