// Bharat Cinema OS · Tier 5.2 · BRF Phase 26 — signers for
// TerrainArchetype, SurfaceSkin, TerrainArchetypeLibrary.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Brf.V1;

public static class TerrainArchetypeSigner
{
    public const string Ns = "cinema.world.brf.archetype";

    public static TerrainArchetype Mint(
        TerrainArchetypeId archetype,
        string geometrySkeletonRef,
        string baseScatterRulesRef,
        IReadOnlyDictionary<ReactionHandleSlot, string> reactionHandleBindings,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (!Enum.IsDefined(typeof(TerrainArchetypeId), archetype))
            throw new InvalidOperationException(Reason($"archetype-undef|{archetype}"));
        if (string.IsNullOrWhiteSpace(geometrySkeletonRef))
            throw new InvalidOperationException(Reason("geometry-blank"));
        if (string.IsNullOrWhiteSpace(baseScatterRulesRef))
            throw new InvalidOperationException(Reason("scatter-blank"));
        ValidateReactions(reactionHandleBindings);

        var draft = new TerrainArchetype(
            Schema:                  TerrainArchetype.SchemaTag,
            Archetype:               archetype,
            Ordinal:                 (int)archetype,
            GeometrySkeletonRef:     geometrySkeletonRef,
            BaseScatterRulesRef:     baseScatterRulesRef,
            ReactionHandleBindings:  reactionHandleBindings,
            ArchetypeHashBlake2bHex: "",
            SignatureHex:            "");
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ArchetypeHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex            = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(TerrainArchetype a, BigInteger eExp, BigInteger n)
    {
        if (a is null) return false;
        if (a.Schema != TerrainArchetype.SchemaTag) return false;
        if (!Enum.IsDefined(typeof(TerrainArchetypeId), a.Archetype)) return false;
        if (a.Ordinal != (int)a.Archetype) return false;
        if (string.IsNullOrWhiteSpace(a.GeometrySkeletonRef)) return false;
        if (string.IsNullOrWhiteSpace(a.BaseScatterRulesRef)) return false;
        try { ValidateReactions(a.ReactionHandleBindings); } catch { return false; }

        var draft = a with { ArchetypeHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), a.ArchetypeHashBlake2bHex, StringComparison.Ordinal))
            return false;
        if (!BigInteger.TryParse(a.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static void ValidateReactions(IReadOnlyDictionary<ReactionHandleSlot, string> r)
    {
        if (r is null) throw new InvalidOperationException(Reason("reactions-null"));
        if (r.Count != TerrainArchetype.ReactionSlotCount)
            throw new InvalidOperationException(Reason($"reactions-count|{r.Count}"));
        foreach (var slot in Enum.GetValues<ReactionHandleSlot>())
        {
            if (!r.TryGetValue(slot, out var v))
                throw new InvalidOperationException(Reason($"reactions-missing|{slot}"));
            if (string.IsNullOrWhiteSpace(v))
                throw new InvalidOperationException(Reason($"reactions-blank|{slot}"));
        }
    }

    private static byte[] CanonicalJson(TerrainArchetype a)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",   a.Schema);
            w.WriteNumber("a",        (int)a.Archetype);
            w.WriteNumber("ord",      a.Ordinal);
            w.WriteString("geo",      a.GeometrySkeletonRef);
            w.WriteString("scatter",  a.BaseScatterRulesRef);
            w.WriteStartArray("reactions");
            foreach (var slot in a.ReactionHandleBindings.Keys.OrderBy(k => (int)k))
            {
                w.WriteStartObject();
                w.WriteNumber("s", (int)slot);
                w.WriteString("v", a.ReactionHandleBindings[slot]);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class SurfaceSkinSigner
{
    public const string Ns = "cinema.world.brf.skin";

    public static SurfaceSkin Mint(
        string skinId, TerrainArchetypeId archetype,
        string paletteHex, string materialLutRef, string ambientBedRef,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(skinId))         throw new InvalidOperationException(Reason("skin-id-blank"));
        if (!Enum.IsDefined(typeof(TerrainArchetypeId), archetype))
            throw new InvalidOperationException(Reason($"archetype-undef|{archetype}"));
        if (string.IsNullOrWhiteSpace(paletteHex))     throw new InvalidOperationException(Reason("palette-blank"));
        if (string.IsNullOrWhiteSpace(materialLutRef)) throw new InvalidOperationException(Reason("material-blank"));
        if (string.IsNullOrWhiteSpace(ambientBedRef))  throw new InvalidOperationException(Reason("ambient-blank"));

        var draft = new SurfaceSkin(
            Schema:             SurfaceSkin.SchemaTag,
            SkinId:             skinId,
            Archetype:          archetype,
            PaletteHex:         paletteHex,
            MaterialLutRef:     materialLutRef,
            AmbientBedRef:      ambientBedRef,
            SkinHashBlake2bHex: "",
            SignatureHex:       "");
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            SkinHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(SurfaceSkin s, BigInteger eExp, BigInteger n)
    {
        if (s is null) return false;
        if (s.Schema != SurfaceSkin.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(s.SkinId)) return false;
        if (!Enum.IsDefined(typeof(TerrainArchetypeId), s.Archetype)) return false;
        if (string.IsNullOrWhiteSpace(s.PaletteHex)) return false;
        if (string.IsNullOrWhiteSpace(s.MaterialLutRef)) return false;
        if (string.IsNullOrWhiteSpace(s.AmbientBedRef)) return false;

        var draft = s with { SkinHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), s.SkinHashBlake2bHex, StringComparison.Ordinal))
            return false;
        if (!BigInteger.TryParse(s.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(SurfaceSkin s)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",   s.Schema);
            w.WriteString("id",       s.SkinId);
            w.WriteNumber("a",        (int)s.Archetype);
            w.WriteString("palette",  s.PaletteHex);
            w.WriteString("material", s.MaterialLutRef);
            w.WriteString("ambient",  s.AmbientBedRef);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class TerrainArchetypeLibrarySigner
{
    public const string Ns = "cinema.world.brf.archetype.library";

    public static TerrainArchetypeLibrary Mint(
        IReadOnlyList<TerrainArchetype> archetypes,
        IReadOnlyList<SurfaceSkin> skins,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (archetypes is null) throw new InvalidOperationException(Reason("archetypes-null"));
        if (skins is null)      throw new InvalidOperationException(Reason("skins-null"));
        if (archetypes.Count != TerrainArchetypeLibrary.ArchetypeRequired)
            throw new InvalidOperationException(Reason($"archetype-count|{archetypes.Count}"));
        if (archetypes.Count > TerrainArchetype.HardCeiling)
            throw new InvalidOperationException(Reason($"archetype-ceiling-breach|{archetypes.Count}"));

        var seen = new HashSet<TerrainArchetypeId>();
        for (int i = 0; i < archetypes.Count; i++)
        {
            var a = archetypes[i];
            if (a is null) throw new InvalidOperationException(Reason($"archetype-null|{i}"));
            if (a.Ordinal != i + 1)
                throw new InvalidOperationException(Reason($"archetype-ordinal|{i}|{a.Ordinal}"));
            if (!seen.Add(a.Archetype))
                throw new InvalidOperationException(Reason($"archetype-duplicate|{a.Archetype}"));
            if (!TerrainArchetypeSigner.Verify(a, eExp, n))
                throw new InvalidOperationException(Reason($"archetype-verify|{a.Archetype}"));
        }
        foreach (var s in skins)
        {
            if (s is null) throw new InvalidOperationException(Reason("skin-null"));
            if (!SurfaceSkinSigner.Verify(s, eExp, n))
                throw new InvalidOperationException(Reason($"skin-verify|{s.SkinId}"));
        }

        var draft = new TerrainArchetypeLibrary(
            Schema:                  TerrainArchetypeLibrary.SchemaTag,
            Archetypes:              archetypes,
            Skins:                   skins,
            LibraryHashBlake2bHex:   "",
            SignatureHex:            "");
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            LibraryHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex          = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(TerrainArchetypeLibrary lib, BigInteger eExp, BigInteger n)
    {
        if (lib is null) return false;
        if (lib.Schema != TerrainArchetypeLibrary.SchemaTag) return false;
        if (lib.Archetypes is null || lib.Archetypes.Count != TerrainArchetypeLibrary.ArchetypeRequired) return false;
        if (lib.Skins is null) return false;
        var seen = new HashSet<TerrainArchetypeId>();
        for (int i = 0; i < lib.Archetypes.Count; i++)
        {
            var a = lib.Archetypes[i];
            if (a is null || a.Ordinal != i + 1) return false;
            if (!seen.Add(a.Archetype)) return false;
            if (!TerrainArchetypeSigner.Verify(a, eExp, n)) return false;
        }
        foreach (var s in lib.Skins)
            if (s is null || !SurfaceSkinSigner.Verify(s, eExp, n)) return false;

        var draft = lib with { LibraryHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), lib.LibraryHashBlake2bHex, StringComparison.Ordinal))
            return false;
        if (!BigInteger.TryParse(lib.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    /// <summary>
    /// Phase-25→Phase-26 wiring: resolve a Phase-25 LokaAnchor's terrain
    /// reference token against a known vocabulary derived from the
    /// 24-archetype enum (case-insensitive name match). Returns true
    /// and the resolved archetype on a hit; false otherwise.
    /// Additive only — Phase-25 record signatures untouched.
    /// </summary>
    public static bool TryResolveAnchorTerrain(LokaAnchor anchor, out TerrainArchetypeId resolved)
    {
        resolved = default;
        if (anchor is null) return false;
        var token = anchor.TerrainArchetypeRef ?? "";
        foreach (var id in Enum.GetValues<TerrainArchetypeId>())
            if (token.Contains(id.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                resolved = id;
                return true;
            }
        return false;
    }

    private static byte[] CanonicalJson(TerrainArchetypeLibrary lib)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", lib.Schema);
            w.WriteStartArray("archetypes");
            foreach (var a in lib.Archetypes) w.WriteStringValue(a.ArchetypeHashBlake2bHex);
            w.WriteEndArray();
            w.WriteStartArray("skins");
            foreach (var s in lib.Skins) w.WriteStringValue(s.SkinHashBlake2bHex);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
