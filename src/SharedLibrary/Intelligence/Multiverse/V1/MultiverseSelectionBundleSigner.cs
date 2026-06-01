// RCOS-L7.5 — MultiverseSelectionBundle signer.
//
// Canonical PascalCase JSON (mirrors E27 FinalAcceptance), strip
// SelectionHashBlake2b + SignatureHex before hashing, Blake2b-256,
// textbook RSA modular sign under the charter triple. Verify checks
// schema, variant count is in [5..20], selected index points to a
// real variant whose bundle hash matches, and the signature.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Intelligence.Multiverse.V1;

public static class MultiverseSelectionBundleSigner
{
    public const string Ns = "cinema.rcos.multiverse";

    public static MultiverseSelectionBundle Assemble(
        string jobId,
        int beatIndex,
        string parentSeedHashBlake2b,
        ImmutableArray<MultiverseVariant> variants,
        int selectedVariantIndex,
        string exploredAtUtcIso)
    {
        if (string.IsNullOrWhiteSpace(jobId)) throw new InvalidOperationException(Reason("jobId-empty"));
        if (beatIndex < 0) throw new InvalidOperationException(Reason("beatIndex-negative"));
        if (string.IsNullOrWhiteSpace(parentSeedHashBlake2b)) throw new InvalidOperationException(Reason("parent-seed-empty"));
        if (variants.IsDefault) throw new InvalidOperationException(Reason("variants-default"));
        if (variants.Length < MultiverseSelectionBundle.MinVariantCount ||
            variants.Length > MultiverseSelectionBundle.MaxVariantCount)
        {
            throw new InvalidOperationException(Reason($"variant-count-out-of-charter-range:{variants.Length}"));
        }
        if (selectedVariantIndex < 0 || selectedVariantIndex >= variants.Length)
            throw new InvalidOperationException(Reason($"selected-index-out-of-range:{selectedVariantIndex}"));
        if (string.IsNullOrWhiteSpace(exploredAtUtcIso))
            throw new InvalidOperationException(Reason("explored-at-empty"));

        // Variant index canonicality: must be 0..N-1 in order.
        for (int i = 0; i < variants.Length; i++)
        {
            if (variants[i].VariantIndex != i)
                throw new InvalidOperationException(Reason($"variant-index-not-canonical:slot={i}|actual={variants[i].VariantIndex}"));
            if (string.IsNullOrWhiteSpace(variants[i].BundleHashBlake2b))
                throw new InvalidOperationException(Reason($"variant-bundle-hash-empty:i={i}"));
            if (string.IsNullOrWhiteSpace(variants[i].ChildSeedHashBlake2b))
                throw new InvalidOperationException(Reason($"variant-child-seed-empty:i={i}"));
            int agg = variants[i].AggregateScoreThousandths;
            if (agg < 0 || agg > 1000)
                throw new InvalidOperationException(Reason($"variant-aggregate-out-of-range:i={i}|agg={agg}"));
        }

        var sel = variants[selectedVariantIndex];

        var sb = new StringBuilder();
        sb.Append(Ns).Append(".frontier:").Append(variants.Length);
        foreach (var v in variants) sb.Append('|').Append(v.BundleHashBlake2b);
        var merkle = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);

        return new MultiverseSelectionBundle(
            Schema: MultiverseSelectionBundle.SchemaTag,
            JobId: jobId,
            BeatIndex: beatIndex,
            ParentSeedHashBlake2b: parentSeedHashBlake2b,
            VariantCount: variants.Length,
            Variants: variants,
            SelectedVariantIndex: selectedVariantIndex,
            SelectedVariantBundleHashBlake2b: sel.BundleHashBlake2b,
            SelectedAggregateScoreThousandths: sel.AggregateScoreThousandths,
            FrontierMerkleHashBlake2b: Convert.ToHexString(merkle.Digest),
            ExploredAtUtcIso: exploredAtUtcIso,
            SelectionHashBlake2b: "",
            SignatureHex: "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null,
        NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(MultiverseSelectionBundle r)
    {
        var stripped = r with { SelectionHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
            JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static MultiverseSelectionBundle Sign(MultiverseSelectionBundle r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (r is null) throw new ArgumentNullException(nameof(r));
        if (!string.Equals(r.Schema, MultiverseSelectionBundle.SchemaTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("schema-mismatch"));
        if (r.VariantCount != r.Variants.Length)
            throw new InvalidOperationException(Reason("variant-count-vs-array-mismatch"));
        if (r.SelectedVariantIndex < 0 || r.SelectedVariantIndex >= r.Variants.Length)
            throw new InvalidOperationException(Reason("selected-index-out-of-range"));
        if (!string.Equals(r.Variants[r.SelectedVariantIndex].BundleHashBlake2b,
                           r.SelectedVariantBundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(Reason("selected-hash-mismatch"));
        }

        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            SelectionHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MultiverseSelectionBundle r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (!string.Equals(r.Schema, MultiverseSelectionBundle.SchemaTag, StringComparison.Ordinal)) return false;
        if (r.Variants.IsDefault) return false;
        if (r.VariantCount != r.Variants.Length) return false;
        if (r.VariantCount < MultiverseSelectionBundle.MinVariantCount ||
            r.VariantCount > MultiverseSelectionBundle.MaxVariantCount) return false;
        if (r.SelectedVariantIndex < 0 || r.SelectedVariantIndex >= r.Variants.Length) return false;
        if (!string.Equals(r.Variants[r.SelectedVariantIndex].BundleHashBlake2b,
                           r.SelectedVariantBundleHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        if (string.IsNullOrEmpty(r.SelectionHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;

        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.SelectionHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
