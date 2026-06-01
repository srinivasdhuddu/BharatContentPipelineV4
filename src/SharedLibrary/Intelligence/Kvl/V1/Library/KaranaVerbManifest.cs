// Bharat Cinema OS · N9 sub-step N9.3 · KaranaVerbManifest + signer.
//
// SchemaTag "cinema.kvl.manifest.v1".
// Body TemplatesCsv = canonical CSV
//   verbId:imnBp:imxBp:dmnMs:dmxMs:bsCount:skChCount:lane
// semicolon-delimited, ordinal-sorted by verbId.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Kvl.V1.Library;

public sealed record KaranaVerbManifest(
    string Schema,
    string TemplatesCsv,
    string ManifestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.kvl.manifest.v1";
}

public static class KaranaVerbManifestSigner
{
    public const string Ns = "cinema.kvl.manifest";

    public static KaranaVerbManifest Assemble(IReadOnlyList<KaranaVerbTemplate> templates)
    {
        ArgumentNullException.ThrowIfNull(templates);
        if (templates.Count == 0)
            throw new InvalidOperationException(Reason("templates-empty"));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var t in templates)
        {
            if (t is null || string.IsNullOrEmpty(t.VerbId))
                throw new InvalidOperationException(Reason("template-csv-malformed"));
            if (!KaranaVerbCatalogue.IsInCatalogue(t.VerbId))
                throw new InvalidOperationException(Reason("verb-id-not-in-catalogue"));
            if (!seen.Add(t.VerbId))
                throw new InvalidOperationException(Reason("verb-id-duplicate"));
            if (t.IntensityMinBp < 0 || t.IntensityMaxBp > 10000 || t.IntensityMinBp > t.IntensityMaxBp)
                throw new InvalidOperationException(Reason("intensity-range-malformed"));
            if (t.DurationMinMilli <= 0 || t.DurationMaxMilli < t.DurationMinMilli)
                throw new InvalidOperationException(Reason("duration-range-malformed"));
            if (t.BlendshapeCount <= 0)
                throw new InvalidOperationException(Reason("blendshape-count-non-positive"));
            if (t.SkeletonChannelCount <= 0)
                throw new InvalidOperationException(Reason("skeleton-channel-non-positive"));
            if (string.IsNullOrWhiteSpace(t.CulturalLane))
                throw new InvalidOperationException(Reason("template-csv-malformed"));
        }

        var sorted = templates.OrderBy(t => t.VerbId, StringComparer.Ordinal).ToList();
        var canonical = string.Join(";", sorted.Select(t =>
            string.Join(":",
                t.VerbId,
                t.IntensityMinBp.ToString(CultureInfo.InvariantCulture),
                t.IntensityMaxBp.ToString(CultureInfo.InvariantCulture),
                t.DurationMinMilli.ToString(CultureInfo.InvariantCulture),
                t.DurationMaxMilli.ToString(CultureInfo.InvariantCulture),
                t.BlendshapeCount.ToString(CultureInfo.InvariantCulture),
                t.SkeletonChannelCount.ToString(CultureInfo.InvariantCulture),
                t.CulturalLane)));

        return new KaranaVerbManifest(
            Schema:              KaranaVerbManifest.SchemaTag,
            TemplatesCsv:        canonical,
            ManifestHashBlake2b: "",
            SignatureHex:        "");
    }

    public static IReadOnlyList<KaranaVerbTemplate> TryParseTemplates(string csv)
    {
        var list = new List<KaranaVerbTemplate>();
        if (string.IsNullOrEmpty(csv)) return list;
        foreach (var row in csv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = row.Split(':');
            if (parts.Length != 8) throw new InvalidOperationException(Reason("template-csv-malformed"));
            list.Add(new KaranaVerbTemplate(
                VerbId:               parts[0],
                IntensityMinBp:       int.Parse(parts[1], CultureInfo.InvariantCulture),
                IntensityMaxBp:       int.Parse(parts[2], CultureInfo.InvariantCulture),
                DurationMinMilli:     int.Parse(parts[3], CultureInfo.InvariantCulture),
                DurationMaxMilli:     int.Parse(parts[4], CultureInfo.InvariantCulture),
                BlendshapeCount:      int.Parse(parts[5], CultureInfo.InvariantCulture),
                SkeletonChannelCount: int.Parse(parts[6], CultureInfo.InvariantCulture),
                CulturalLane:         parts[7]));
        }
        return list;
    }

    private static byte[] CanonicalJson(KaranaVerbManifest r)
    {
        var stripped = r with { ManifestHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false, PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static KaranaVerbManifest Sign(KaranaVerbManifest r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ManifestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(KaranaVerbManifest r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ManifestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))        return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ManifestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
