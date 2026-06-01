// Bharat Cinema OS · Phase U (Universal Cast Substrate) · skeleton signer.
//
// Pure-static deterministic assembler + signer for the universal
// CharacterRegistry. Mirrors the NES signer pattern established by
// FilmIdentityAssembler, BseScoreMixSigner, EcosystemPatchSpecSigner,
// ShaderVfxPatchSpecSigner: canonical JSON (with hash+sig stripped)
// -> Blake2b-256 -> textbook RSA charter triple sign+verify.
//
// V6n scope: skeleton only. AssembleEmpty() returns a zero-entry
// registry; AssembleWithEntries(...) materialises the registry from a
// caller-supplied roster; per-entry hashing + signing is also exposed
// so call-site refactors can mint entries one at a time without
// resigning the whole registry on every change.
//
// Forbidden-literal Roslyn analyzer (Phase U gate #7) is a SEPARATE
// follow-up - this file ships only the signed substrate primitives.
//
// Reason-trace Ns = "cinema.cast.registry".

namespace SharedLibrary.Intelligence.Cast.V1.Registry;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

public static class CharacterRegistrySigner
{
    public const string Ns = "cinema.cast.registry";

    public const string RegistryVersion = "v1.0.0";

    // ─── empty-skeleton assembly ──────────────────────────────────────
    public static CharacterRegistry AssembleEmpty()
        => new CharacterRegistry(
            Schema:               CharacterRegistry.SchemaTag,
            RegistryVersion:      RegistryVersion,
            Entries:              Array.Empty<CharacterRegistryEntry>(),
            RegistryHashBlake2b:  string.Empty,
            SignatureHex:         string.Empty);

    public static CharacterRegistry AssembleWithEntries(IReadOnlyList<CharacterRegistryEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return new CharacterRegistry(
            Schema:               CharacterRegistry.SchemaTag,
            RegistryVersion:      RegistryVersion,
            Entries:              entries,
            RegistryHashBlake2b:  string.Empty,
            SignatureHex:         string.Empty);
    }

    // ─── per-entry mint (used during 150-site refactor) ───────────────
    public static CharacterRegistryEntry AssembleEntry(
        string                              characterId,
        string                              displayName,
        string                              rigHashBlake2b,
        string                              meshHashBlake2b,
        string                              blendshapeSetHashBlake2b,
        string                              voiceDnaHashBlake2b,
        IReadOnlyList<string>               permittedActingVerbs,
        IReadOnlyDictionary<string, string> culturalOverlayHashByNativityLane,
        IReadOnlyList<string>               promptTemplateIds)
    {
        ArgumentNullException.ThrowIfNull(characterId);
        ArgumentNullException.ThrowIfNull(displayName);
        ArgumentNullException.ThrowIfNull(rigHashBlake2b);
        ArgumentNullException.ThrowIfNull(meshHashBlake2b);
        ArgumentNullException.ThrowIfNull(blendshapeSetHashBlake2b);
        ArgumentNullException.ThrowIfNull(voiceDnaHashBlake2b);
        ArgumentNullException.ThrowIfNull(permittedActingVerbs);
        ArgumentNullException.ThrowIfNull(culturalOverlayHashByNativityLane);
        ArgumentNullException.ThrowIfNull(promptTemplateIds);

        // IdentityHash = Blake2b(rig || mesh || blendshape || voice).
        // Same across all nativity lanes (cultural overlay differs but
        // does NOT enter the identity hash).
        var identityBytes = System.Text.Encoding.UTF8.GetBytes(
            rigHashBlake2b + "|" +
            meshHashBlake2b + "|" +
            blendshapeSetHashBlake2b + "|" +
            voiceDnaHashBlake2b);
        var identityHash  = Blake2bHash.Hash(identityBytes, 32);

        return new CharacterRegistryEntry(
            Schema:                            CharacterRegistryEntry.SchemaTag,
            CharacterId:                       characterId,
            DisplayName:                       displayName,
            IdentityHashBlake2b:               Convert.ToHexString(identityHash.Digest),
            RigHashBlake2b:                    rigHashBlake2b,
            MeshHashBlake2b:                   meshHashBlake2b,
            BlendshapeSetHashBlake2b:          blendshapeSetHashBlake2b,
            VoiceDnaHashBlake2b:               voiceDnaHashBlake2b,
            PermittedActingVerbs:              permittedActingVerbs,
            CulturalOverlayHashByNativityLane: culturalOverlayHashByNativityLane,
            PromptTemplateIds:                 promptTemplateIds,
            EntryHashBlake2b:                  string.Empty,
            SignatureHex:                      string.Empty);
    }

    // ─── per-entry sign + verify ──────────────────────────────────────
    public static CharacterRegistryEntry SignEntry(CharacterRegistryEntry entry, BigInteger d, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var bytes = CanonicalJsonEntry(entry);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return entry with
        {
            EntryHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool VerifyEntry(CharacterRegistryEntry entry, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (string.IsNullOrEmpty(entry.EntryHashBlake2b)) return false;
        if (string.IsNullOrEmpty(entry.SignatureHex))     return false;
        var bytes = CanonicalJsonEntry(entry);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), entry.EntryHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + entry.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    // ─── registry-level sign + verify ─────────────────────────────────
    public static CharacterRegistry Sign(CharacterRegistry registry, BigInteger d, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(registry);
        var bytes = CanonicalJsonRegistry(registry);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return registry with
        {
            RegistryHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CharacterRegistry registry, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(registry);
        if (string.IsNullOrEmpty(registry.RegistryHashBlake2b)) return false;
        if (string.IsNullOrEmpty(registry.SignatureHex))        return false;
        var bytes = CanonicalJsonRegistry(registry);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), registry.RegistryHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + registry.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    // ─── canonical JSON (strip hash+sig before hashing) ───────────────
    private static byte[] CanonicalJsonEntry(CharacterRegistryEntry entry)
    {
        var stripped = entry with { EntryHashBlake2b = string.Empty, SignatureHex = string.Empty };
        return Serialize(stripped);
    }

    private static byte[] CanonicalJsonRegistry(CharacterRegistry registry)
    {
        var stripped = registry with { RegistryHashBlake2b = string.Empty, SignatureHex = string.Empty };
        return Serialize(stripped);
    }

    private static byte[] Serialize<T>(T value)
    {
        var opts = new JsonSerializerOptions
        {
            WriteIndented        = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy  = null,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, value, opts);
        return ms.ToArray();
    }
}
