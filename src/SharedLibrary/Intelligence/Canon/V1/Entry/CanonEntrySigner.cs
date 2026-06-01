// Bharat Cinema OS · E17.C1 — Canon entry signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Canon.V1.Entry;

public static class CanonEntrySigner
{
    public const string Ns = "cinema.canon.entry";

    public static CanonEntry Assemble(string entryId, string tradition, string archetypeTag, long toneMicro)
    {
        if (string.IsNullOrWhiteSpace(entryId)) throw new InvalidOperationException(Reason("entry-id-empty"));
        if (string.IsNullOrWhiteSpace(tradition)) throw new InvalidOperationException(Reason("tradition-empty"));
        if (string.IsNullOrWhiteSpace(archetypeTag)) throw new InvalidOperationException(Reason("archetype-tag-empty"));
        return new CanonEntry(
            Schema: CanonEntry.SchemaTag,
            EntryId: entryId,
            Tradition: tradition,
            ArchetypeTag: archetypeTag,
            ToneMicro: toneMicro,
            EntryHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(CanonEntry e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var stripped = e with { EntryHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static CanonEntry Sign(CanonEntry e, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(e);
        var bytes = CanonicalJson(e);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return e with
        {
            EntryHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CanonEntry e, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (string.IsNullOrEmpty(e.EntryHashBlake2b)) return false;
        if (string.IsNullOrEmpty(e.SignatureHex)) return false;
        var bytes = CanonicalJson(e);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), e.EntryHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + e.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
