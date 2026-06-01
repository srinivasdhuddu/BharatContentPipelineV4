// Bharat Cinema OS · E6.A2 — Asset dedup auditor.

using System;
using System.Collections.Immutable;
using System.Linq;

namespace SharedLibrary.Intelligence.Assets.V2.Dedup;

/// <summary>
/// Pure-static dedup auditor. Given an existing registry snapshot
/// (key + sha pairs) and an incoming (kind, sha), decides whether
/// the incoming asset is a Reuse, NewAsset, or signals a Collision.
/// </summary>
public static class AssetDedupAuditor
{
    public const string Ns = "cinema.assets.real.dedup.audit";

    public static AssetDedupVerdict Audit(
        ImmutableArray<(string Key, string ExistingSha)> existing,
        AssetKind3D incomingKind,
        string incomingSha256Hex)
    {
        if (existing.IsDefault)
        {
            throw new ArgumentException($"{Ns}|existing-array-default", nameof(existing));
        }
        ArgumentException.ThrowIfNullOrWhiteSpace(incomingSha256Hex);

        var incomingKey = AssetDedupKey.Build(incomingKind, incomingSha256Hex);
        var shaUpper = incomingSha256Hex.ToUpperInvariant();

        var matches = existing
            .Where(e => string.Equals(e.Key, incomingKey, StringComparison.Ordinal))
            .ToImmutableArray();

        if (matches.Length == 0)
        {
            return new AssetDedupVerdict(
                AssetDedupVerdict.VerdictNewAsset,
                incomingKey,
                $"{Ns}|new|key={incomingKey}");
        }

        // All matches MUST share the same sha (key encodes the sha).
        // If not, the registry is corrupted.
        if (matches.Any(m => !string.Equals(m.ExistingSha.ToUpperInvariant(), shaUpper, StringComparison.Ordinal)))
        {
            return new AssetDedupVerdict(
                AssetDedupVerdict.VerdictCollision,
                incomingKey,
                $"{Ns}|collision|key={incomingKey}|incomingSha={shaUpper}");
        }

        return new AssetDedupVerdict(
            AssetDedupVerdict.VerdictReuse,
            incomingKey,
            $"{Ns}|reuse|key={incomingKey}|matches={matches.Length}");
    }
}
