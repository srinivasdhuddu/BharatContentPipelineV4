// Bharat Cinema OS · E6.A2 — Asset dedup key.

using System;

namespace SharedLibrary.Intelligence.Assets.V2.Dedup;

/// <summary>
/// Canonical asset dedup key. Form: <c>{kind3D}|{SHA256_HEX_UPPER}</c>.
/// Two assets share a key iff they share a kind AND share bytes.
/// </summary>
public static class AssetDedupKey
{
    public const string Ns = "cinema.assets.real.dedup.key";

    public static string Build(AssetKind3D kind, string contentSha256Hex)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentSha256Hex);
        if (contentSha256Hex.Length != 64)
        {
            throw new ArgumentException(
                $"{Ns}|bad-sha-length|len={contentSha256Hex.Length}|expected=64",
                nameof(contentSha256Hex));
        }
        return $"{kind.ToFolderName()}|{contentSha256Hex.ToUpperInvariant()}";
    }
}
