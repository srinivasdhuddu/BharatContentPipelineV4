// Bharat Cinema OS · Stage-1 Development · E0.5.S5 — CIL #2 cache key.
//
// Blake2b-256 hex digest over canonical JSON of
// (seed, modelVersionWeightsHash, perAxis sorted by Axis, regenAttempts).
//
// Same inputs → byte-equal CacheKeyHex across runs / OSes / cultures.
// Permuting input verdict order does not change the key (sorted).

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Lab.SelfCert;

public static class SelfCertCacheKey
{
    public const string Ns = "cinema.dev.selfcert.cachekey";

    public static string Compute(
        string seed,
        string modelVersionWeightsHash,
        ImmutableArray<SelfCertVerdict> perAxis,
        int regenAttempts)
    {
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(modelVersionWeightsHash);
        if (perAxis.IsDefault) throw new ArgumentNullException(nameof(perAxis));

        var sortedAxes = perAxis.OrderBy(v => v.Axis, StringComparer.Ordinal).ToArray();

        var payload = new CanonicalPayload(
            Seed: seed,
            ModelVersionWeightsHash: modelVersionWeightsHash,
            RegenAttempts: regenAttempts,
            PerAxis: sortedAxes);

        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            // Verdicts for Skipped/Frozen axes may carry NaN scores;
            // permit named literals so the canonical bytes are stable.
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals,
        };

        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions
        {
            Indented = false,
            SkipValidation = false,
        }))
        {
            JsonSerializer.Serialize(writer, payload, opts);
        }

        var hash = Blake2bHash.Hash(ms.ToArray(), 32);
        return Convert.ToHexString(hash.Digest);
    }

    private sealed record CanonicalPayload(
        string Seed,
        string ModelVersionWeightsHash,
        int RegenAttempts,
        SelfCertVerdict[] PerAxis);
}
