// Bharat Cinema OS · Tier 5.1 · BRF Phase 25 — signer + verifier for
// signed LokaAnchor and LokaManifest. Charter RSA D=2753 E=17 N=3233.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.Taxonomy.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Brf.V1;

public static class LokaAnchorSigner
{
    public const string Ns = "cinema.world.brf.anchor";

    public static LokaAnchor Mint(
        LokaAnchorId loka,
        IReadOnlyDictionary<EmotionFieldId, double> rasaDominance,
        double fieldBias,
        double pressureBias,
        string terrainArchetypeRef,
        LanguageNativityLane culturalLane,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (!Enum.IsDefined(typeof(LokaAnchorId), loka))
            throw new InvalidOperationException(Reason($"loka-undef|{loka}"));
        ValidateRasa(rasaDominance);
        ValidateBias(fieldBias,    nameof(fieldBias));
        ValidateBias(pressureBias, nameof(pressureBias));
        if (string.IsNullOrWhiteSpace(terrainArchetypeRef))
            throw new InvalidOperationException(Reason("terrain-ref-blank"));
        if (!Enum.IsDefined(typeof(LanguageNativityLane), culturalLane))
            throw new InvalidOperationException(Reason($"lane-undef|{culturalLane}"));

        var draft = new LokaAnchor(
            Schema:                LokaAnchor.SchemaTag,
            Loka:                  loka,
            Ordinal:               (int)loka,
            RasaDominance:         rasaDominance,
            FieldBias:             fieldBias,
            PressureBias:          pressureBias,
            TerrainArchetypeRef:   terrainArchetypeRef,
            CulturalLane:          culturalLane,
            AnchorHashBlake2bHex:  "",
            SignatureHex:          "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            AnchorHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(LokaAnchor a, BigInteger eExp, BigInteger n)
    {
        if (a is null) return false;
        if (a.Schema != LokaAnchor.SchemaTag) return false;
        if (!Enum.IsDefined(typeof(LokaAnchorId), a.Loka)) return false;
        if (a.Ordinal != (int)a.Loka) return false;
        try { ValidateRasa(a.RasaDominance); ValidateBias(a.FieldBias, "f"); ValidateBias(a.PressureBias, "p"); }
        catch { return false; }
        if (string.IsNullOrWhiteSpace(a.TerrainArchetypeRef)) return false;
        if (!Enum.IsDefined(typeof(LanguageNativityLane), a.CulturalLane)) return false;

        var draft = a with { AnchorHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), a.AnchorHashBlake2bHex, StringComparison.Ordinal))
            return false;
        if (!BigInteger.TryParse(a.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static void ValidateRasa(IReadOnlyDictionary<EmotionFieldId, double> rasa)
    {
        if (rasa is null) throw new InvalidOperationException(Reason("rasa-null"));
        if (rasa.Count != LokaAnchor.RasaChannelCount)
            throw new InvalidOperationException(Reason($"rasa-count|{rasa.Count}"));
        double sum = 0.0;
        foreach (var ef in Enum.GetValues<EmotionFieldId>())
        {
            if (!rasa.TryGetValue(ef, out var v))
                throw new InvalidOperationException(Reason($"rasa-missing-channel|{ef}"));
            if (double.IsNaN(v) || double.IsInfinity(v))
                throw new InvalidOperationException(Reason($"rasa-not-finite|{ef}"));
            if (v < LokaAnchor.ChannelMin || v > LokaAnchor.ChannelMax)
                throw new InvalidOperationException(Reason($"rasa-oor|{ef}|{v}"));
            sum += v;
        }
        if (Math.Abs(sum - LokaAnchor.L1Target) > LokaAnchor.L1Tolerance)
            throw new InvalidOperationException(Reason($"rasa-l1|{sum}"));
    }

    private static void ValidateBias(double v, string name)
    {
        if (double.IsNaN(v) || double.IsInfinity(v))
            throw new InvalidOperationException(Reason($"{name}-not-finite"));
        if (v < LokaAnchor.BiasMin || v > LokaAnchor.BiasMax)
            throw new InvalidOperationException(Reason($"{name}-oor|{v}"));
    }

    private static byte[] CanonicalJson(LokaAnchor a)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",  a.Schema);
            w.WriteNumber("loka",    (int)a.Loka);
            w.WriteNumber("ord",     a.Ordinal);
            w.WriteStartArray("rasa");
            foreach (var ef in a.RasaDominance.Keys.OrderBy(k => (int)k))
            {
                w.WriteStartObject();
                w.WriteNumber("k", (int)ef);
                w.WriteNumber("v", a.RasaDominance[ef]);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteNumber("fbias",   a.FieldBias);
            w.WriteNumber("pbias",   a.PressureBias);
            w.WriteString("terrain", a.TerrainArchetypeRef);
            w.WriteNumber("lane",    (int)a.CulturalLane);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class LokaManifestSigner
{
    public const string Ns = "cinema.world.brf.loka.manifest";

    public static LokaManifest Mint(
        IReadOnlyList<LokaAnchor> anchors,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (anchors is null) throw new InvalidOperationException(Reason("anchors-null"));
        if (anchors.Count != LokaManifest.AnchorCardinality)
            throw new InvalidOperationException(Reason($"anchor-count|{anchors.Count}"));

        // Strictly-ascending ordinal 1..12 AND each Loka appears exactly once.
        var seenLokas = new HashSet<LokaAnchorId>();
        for (int i = 0; i < anchors.Count; i++)
        {
            var a = anchors[i];
            if (a is null)
                throw new InvalidOperationException(Reason($"anchor-null|{i}"));
            if (a.Ordinal != i + 1)
                throw new InvalidOperationException(Reason($"anchor-ordinal-out-of-order|{i}|{a.Ordinal}"));
            if (!seenLokas.Add(a.Loka))
                throw new InvalidOperationException(Reason($"anchor-loka-duplicate|{a.Loka}"));
            if (!LokaAnchorSigner.Verify(a, eExp, n))
                throw new InvalidOperationException(Reason($"anchor-verify-failed|{a.Loka}"));
        }

        var draft = new LokaManifest(
            Schema:                  LokaManifest.SchemaTag,
            Anchors:                 anchors,
            ManifestHashBlake2bHex:  "",
            SignatureHex:            "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ManifestHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex           = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(LokaManifest m, BigInteger eExp, BigInteger n)
    {
        if (m is null) return false;
        if (m.Schema != LokaManifest.SchemaTag) return false;
        if (m.Anchors is null || m.Anchors.Count != LokaManifest.AnchorCardinality) return false;
        var seen = new HashSet<LokaAnchorId>();
        for (int i = 0; i < m.Anchors.Count; i++)
        {
            var a = m.Anchors[i];
            if (a is null || a.Ordinal != i + 1) return false;
            if (!seen.Add(a.Loka)) return false;
            if (!LokaAnchorSigner.Verify(a, eExp, n)) return false;
        }
        var draft = m with { ManifestHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), m.ManifestHashBlake2bHex, StringComparison.Ordinal))
            return false;
        if (!BigInteger.TryParse(m.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(LokaManifest m)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", m.Schema);
            w.WriteStartArray("anchors");
            foreach (var a in m.Anchors)
                w.WriteStringValue(a.AnchorHashBlake2bHex);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
