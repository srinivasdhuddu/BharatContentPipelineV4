// Bharat Cinema OS · Tier 4.5 · CharacterKit assembler + signer.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.Taxonomy.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.CharacterKit.V1;

public static class CharacterKitAssembler
{
    public const string Ns = "cinema.character.kit.assembler";

    /// <summary>
    /// Composes the Identity hash — INVARIANT across cultural overlay
    /// variations (Claim #11). Same five hashes ⇒ same IdentityHash
    /// regardless of which subset of nativity overlays are bound.
    /// </summary>
    public static string ComputeIdentityHash(
        string rigHashHex,
        string meshHashHex,
        string blendshapeSetHashHex,
        string voiceDnaHashHex,
        IReadOnlyList<string> permittedVerbs)
    {
        ValidateHex(rigHashHex,            nameof(rigHashHex));
        ValidateHex(meshHashHex,           nameof(meshHashHex));
        ValidateHex(blendshapeSetHashHex,  nameof(blendshapeSetHashHex));
        ValidateHex(voiceDnaHashHex,       nameof(voiceDnaHashHex));
        if (permittedVerbs is null || permittedVerbs.Count < CharacterKit.MinPermittedVerbs)
            throw new InvalidOperationException(Reason("permitted-verbs-too-few"));
        foreach (var v in permittedVerbs)
            if (string.IsNullOrWhiteSpace(v))
                throw new InvalidOperationException(Reason("permitted-verb-blank"));

        var sb = new StringBuilder(rigHashHex.Length * 5 + 32);
        sb.Append(rigHashHex).Append('|')
          .Append(meshHashHex).Append('|')
          .Append(blendshapeSetHashHex).Append('|')
          .Append(voiceDnaHashHex).Append('|');
        foreach (var v in permittedVerbs.OrderBy(s => s, StringComparer.Ordinal))
            sb.Append(v).Append(';');

        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }

    private static void ValidateHex(string hex, string name)
    {
        if (string.IsNullOrEmpty(hex) || hex.Length != CharacterKit.HashHexBytes)
            throw new InvalidOperationException(Reason($"hash-hex-len|{name}|{hex?.Length ?? 0}"));
        for (int i = 0; i < hex.Length; i++)
        {
            var c = hex[i];
            bool ok = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F');
            if (!ok) throw new InvalidOperationException(Reason($"hash-hex-char|{name}|{c}"));
        }
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class CharacterKitSigner
{
    public const string Ns = "cinema.character.kit.signer";

    public static CharacterKit Mint(
        string characterId,
        string rigHashHex,
        string meshHashHex,
        string blendshapeSetHashHex,
        string voiceDnaHashHex,
        IReadOnlyList<string> permittedVerbs,
        IReadOnlyDictionary<LanguageNativityLane, string> overlays,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            throw new InvalidOperationException(Reason("character-id-blank"));
        if (overlays is null)
            throw new InvalidOperationException(Reason("overlays-null"));

        // Identity (invariant under overlay set).
        var idHash = CharacterKitAssembler.ComputeIdentityHash(
            rigHashHex, meshHashHex, blendshapeSetHashHex, voiceDnaHashHex, permittedVerbs);

        // Per-overlay validation — must be valid 64-char hex, lane must be defined.
        foreach (var (lane, hex) in overlays)
        {
            if (!Enum.IsDefined(typeof(LanguageNativityLane), lane))
                throw new InvalidOperationException(Reason($"overlay-lane-undef|{lane}"));
            if (string.IsNullOrEmpty(hex) || hex.Length != CharacterKit.HashHexBytes)
                throw new InvalidOperationException(Reason($"overlay-hex-len|{lane}|{hex?.Length ?? 0}"));
            foreach (var c in hex)
            {
                bool ok = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F');
                if (!ok) throw new InvalidOperationException(Reason($"overlay-hex-char|{lane}"));
            }
        }

        var draft = new CharacterKit(
            Schema:               CharacterKit.SchemaTag,
            CharacterId:          characterId,
            RigHashHex:           rigHashHex,
            MeshHashHex:          meshHashHex,
            BlendshapeSetHashHex: blendshapeSetHashHex,
            VoiceDnaHashHex:      voiceDnaHashHex,
            PermittedVerbs:       permittedVerbs,
            Overlays:             overlays,
            IdentityHashBlake2bHex: idHash,
            KitHashBlake2bHex:    "",
            SignatureHex:         "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            KitHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CharacterKit k, BigInteger eExp, BigInteger n)
    {
        if (k is null) return false;
        if (k.Schema != CharacterKit.SchemaTag) return false;

        // Re-derive identity — must equal stored IdentityHash. This is
        // the linchpin: any tamper of rig/mesh/blend/voice/verbs breaks
        // the identity invariant; any overlay tamper breaks the kit hash.
        string expectedIdentity;
        try
        {
            expectedIdentity = CharacterKitAssembler.ComputeIdentityHash(
                k.RigHashHex, k.MeshHashHex, k.BlendshapeSetHashHex,
                k.VoiceDnaHashHex, k.PermittedVerbs);
        }
        catch { return false; }
        if (!string.Equals(expectedIdentity, k.IdentityHashBlake2bHex, StringComparison.Ordinal))
            return false;

        var draft = k with { KitHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), k.KitHashBlake2bHex, StringComparison.Ordinal))
            return false;

        if (!BigInteger.TryParse(k.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(CharacterKit k)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",    k.Schema);
            w.WriteString("id",        k.CharacterId);
            w.WriteString("rig",       k.RigHashHex);
            w.WriteString("mesh",      k.MeshHashHex);
            w.WriteString("blend",     k.BlendshapeSetHashHex);
            w.WriteString("voice_dna", k.VoiceDnaHashHex);
            w.WriteString("identity",  k.IdentityHashBlake2bHex);
            w.WriteStartArray("verbs");
            foreach (var v in k.PermittedVerbs.OrderBy(s => s, StringComparer.Ordinal)) w.WriteStringValue(v);
            w.WriteEndArray();
            w.WriteStartArray("overlays");
            foreach (var kv in k.Overlays.OrderBy(p => (int)p.Key))
            {
                w.WriteStartObject();
                w.WriteNumber("lane", (int)kv.Key);
                w.WriteString("hash", kv.Value);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
