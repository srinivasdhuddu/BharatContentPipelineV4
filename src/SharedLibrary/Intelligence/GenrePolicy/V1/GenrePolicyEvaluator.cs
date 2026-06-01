// Bharat Cinema OS · Tier 4.1 · GenrePolicyEvaluator + manifest signer.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.GenrePolicy.V1;

public static class GenrePolicyEvaluator
{
    public const string Ns = "cinema.taxonomy.genre.evaluator";

    public static GenrePolicy Resolve(GenrePolicyManifest manifest, GenreId genre)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ValidateManifestStructure(manifest);
        var hit = manifest.Policies.FirstOrDefault(p => p.Genre == genre);
        if (hit is null) throw new InvalidOperationException(Reason($"unknown-genre|{genre}"));
        return hit;
    }

    public static void ValidateManifestStructure(GenrePolicyManifest m)
    {
        if (m.Schema != GenrePolicyManifest.SchemaTag)
            throw new InvalidOperationException(Reason($"manifest-schema-drift|{m.Schema}"));
        if (m.Policies is null || m.Policies.Count != GenrePolicyManifest.GenreCount)
            throw new InvalidOperationException(Reason($"manifest-policy-count|{m.Policies?.Count ?? 0}"));

        var seen = new HashSet<GenreId>();
        var prev = 0;
        foreach (var p in m.Policies)
        {
            if (p is null) throw new InvalidOperationException(Reason("policy-null"));
            if ((int)p.Genre != p.GenreOrdinal)
                throw new InvalidOperationException(Reason($"policy-ordinal-mismatch|{p.Genre}|{p.GenreOrdinal}"));
            if (p.GenreOrdinal <= prev)
                throw new InvalidOperationException(Reason($"policy-not-ascending|{p.GenreOrdinal}|prev={prev}"));
            if (!seen.Add(p.Genre))
                throw new InvalidOperationException(Reason($"policy-duplicate|{p.Genre}"));
            ValidatePolicy(p);
            prev = p.GenreOrdinal;
        }
    }

    public static void ValidatePolicy(GenrePolicy p)
    {
        if (double.IsNaN(p.ThetaLeaveCeiling) || double.IsInfinity(p.ThetaLeaveCeiling))
            throw new InvalidOperationException(Reason($"theta-non-finite|{p.ThetaLeaveCeiling}"));
        if (p.ThetaLeaveCeiling < GenrePolicy.ThetaMin || p.ThetaLeaveCeiling > GenrePolicy.ThetaMax)
            throw new InvalidOperationException(Reason($"theta-out-of-range|{p.ThetaLeaveCeiling}"));
        if (p.RasaBiases is null || p.RasaBiases.Count == 0)
            throw new InvalidOperationException(Reason("rasa-biases-empty"));

        var seen = new HashSet<EmotionFieldId>();
        var sum  = 0.0;
        foreach (var b in p.RasaBiases)
        {
            if (b is null) throw new InvalidOperationException(Reason("rasa-bias-null"));
            if ((int)b.Rasa != b.RasaOrdinal)
                throw new InvalidOperationException(Reason($"rasa-ordinal-mismatch|{b.Rasa}|{b.RasaOrdinal}"));
            if (!seen.Add(b.Rasa))
                throw new InvalidOperationException(Reason($"rasa-duplicate|{b.Rasa}"));
            if (double.IsNaN(b.Weight) || double.IsInfinity(b.Weight))
                throw new InvalidOperationException(Reason($"rasa-weight-non-finite|{b.Weight}"));
            if (b.Weight < RasaBias.WeightMin || b.Weight > RasaBias.WeightMax)
                throw new InvalidOperationException(Reason($"rasa-weight-out-of-range|{b.Weight}"));
            sum += b.Weight;
        }
        if (Math.Abs(sum - 1.0) > GenrePolicy.L1NormTolerance)
            throw new InvalidOperationException(Reason($"rasa-bias-not-l1-normalised|{sum}"));
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class GenrePolicyManifestSigner
{
    public const string Ns = "cinema.taxonomy.genre.manifest";

    public static string ComputeContentId(IReadOnlyList<GenrePolicy> policies)
    {
        var sb = new StringBuilder();
        foreach (var p in policies.OrderBy(x => x.GenreOrdinal))
        {
            sb.Append(p.GenreOrdinal).Append(':')
              .Append(p.ThetaLeaveCeiling.ToString("G17", CultureInfo.InvariantCulture)).Append(':');
            foreach (var b in p.RasaBiases.OrderBy(x => x.RasaOrdinal))
                sb.Append(b.RasaOrdinal).Append('=')
                  .Append(b.Weight.ToString("G17", CultureInfo.InvariantCulture)).Append(',');
            sb.Append('|');
        }
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }

    public static GenrePolicyManifest Mint(
        IReadOnlyList<GenrePolicy> policies,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(policies);
        var draft = new GenrePolicyManifest(
            Schema:               GenrePolicyManifest.SchemaTag,
            Policies:             policies,
            ContentIdBlake2b:     ComputeContentId(policies),
            ManifestHashBlake2b:  "",
            SignatureHex:         "");
        GenrePolicyEvaluator.ValidateManifestStructure(draft);

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ManifestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(GenrePolicyManifest m, BigInteger eExp, BigInteger n)
    {
        if (m is null) return false;
        if (m.Schema != GenrePolicyManifest.SchemaTag) return false;
        try { GenrePolicyEvaluator.ValidateManifestStructure(m); } catch { return false; }
        if (!string.Equals(ComputeContentId(m.Policies), m.ContentIdBlake2b, StringComparison.Ordinal)) return false;

        var draft = m with { ManifestHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), m.ManifestHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(m.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(GenrePolicyManifest m)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",     m.Schema);
            w.WriteString("content_id", m.ContentIdBlake2b);
            w.WriteStartArray("policies");
            foreach (var p in m.Policies.OrderBy(x => x.GenreOrdinal))
            {
                w.WriteStartObject();
                w.WriteNumber("ordinal", p.GenreOrdinal);
                w.WriteNumber("theta",   p.ThetaLeaveCeiling);
                w.WriteStartArray("biases");
                foreach (var b in p.RasaBiases.OrderBy(x => x.RasaOrdinal))
                {
                    w.WriteStartObject();
                    w.WriteNumber("rasa",   b.RasaOrdinal);
                    w.WriteNumber("weight", b.Weight);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }
}
