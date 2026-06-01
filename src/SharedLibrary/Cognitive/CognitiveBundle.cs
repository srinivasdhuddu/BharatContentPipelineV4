using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Cognitive;

/// <summary>
/// COGNITIVE-LOCK Phase 12.2 — bundle of cognitive-layer outputs whose
/// Blake2b-256 hash is embedded into <c>ProvenanceClaim.PrimitiveCallCounts</c>
/// as <c>cil.digest:&lt;short&gt;</c> AND surfaced as a top-level
/// <c>CognitiveBundleHash</c> on the publish receipt. Tampering with any
/// CIL output flips the bundle hash and breaks the existing signature
/// path — verifiers don't need to learn a new signature primitive.
/// </summary>
public sealed record CognitiveBundle(
    string OutcomeDigest,
    string IntentDigest,
    string AdaptiveDigest,
    string ExperienceDigest)
{
    public static readonly CognitiveBundle Empty = new("", "", "", "");
}

public static class CognitiveBundleHasher
{
    private const string Ns = "VL.cog.cil.bundle";

    /// <summary>Canonical UTF-8 JSON in axis-sorted order so two equal
    /// bundles produce byte-equal canonical bytes.</summary>
    public static byte[] CanonicalJson(CognitiveBundle bundle)
    {
        if (bundle is null) throw new ArgumentNullException(nameof(bundle));
        var ordered = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["adaptive"]   = bundle.AdaptiveDigest   ?? "",
            ["experience"] = bundle.ExperienceDigest ?? "",
            ["intent"]     = bundle.IntentDigest     ?? "",
            ["outcome"]    = bundle.OutcomeDigest    ?? "",
        };
        return JsonSerializer.SerializeToUtf8Bytes(ordered);
    }

    /// <summary>Blake2b-256 hex digest of the canonical bundle bytes.</summary>
    public static string Hash(CognitiveBundle bundle)
    {
        var bytes = CanonicalJson(bundle);
        var digest = Blake2bHash.Hash(bytes, 32).Digest;
        var sb = new StringBuilder(digest.Length * 2);
        foreach (var b in digest) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    /// <summary>Short identifier suitable for embedding into
    /// <c>PrimitiveCallCounts</c> as <c>cil.digest:&lt;short&gt;</c>.</summary>
    public static string ShortHash(CognitiveBundle bundle, int chars = 12)
    {
        var full = Hash(bundle);
        return full[..Math.Min(chars, full.Length)];
    }
}
