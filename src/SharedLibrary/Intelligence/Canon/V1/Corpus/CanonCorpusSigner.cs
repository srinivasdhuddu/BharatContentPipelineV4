// Bharat Cinema OS · E17.C3 — Canon corpus signer.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Canon.V1.Entry;
using SharedLibrary.Intelligence.Canon.V1.Link;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Canon.V1.Corpus;

public static class CanonCorpusSigner
{
    public const string Ns = "cinema.canon.corpus";

    public static CanonCorpus Assemble(
        ImmutableArray<CanonEntry> entries,
        ImmutableArray<CanonLink> links,
        BigInteger eExp, BigInteger n)
    {
        if (entries.IsDefault) throw new InvalidOperationException(Reason("entries-default"));
        if (entries.Length == 0) throw new InvalidOperationException(Reason("entries-empty"));
        if (links.IsDefault) throw new InvalidOperationException(Reason("links-default"));

        var idSet = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in entries)
        {
            if (!CanonEntrySigner.Verify(e, eExp, n))
                throw new InvalidOperationException(Reason("entry-unsigned"));
            if (!idSet.Add(e.EntryId))
                throw new InvalidOperationException(Reason("entry-id-duplicate"));
        }
        foreach (var l in links)
        {
            if (!CanonLinkSigner.Verify(l, eExp, n))
                throw new InvalidOperationException(Reason("link-unsigned"));
            if (!idSet.Contains(l.FromEntryId) || !idSet.Contains(l.ToEntryId))
                throw new InvalidOperationException(Reason("link-references-missing-entry"));
        }
        return new CanonCorpus(
            Schema: CanonCorpus.SchemaTag,
            Entries: entries,
            Links: links,
            CorpusHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(CanonCorpus c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var stripped = c with { CorpusHashBlake2b = "", SignatureHex = "" };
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

    public static CanonCorpus Sign(CanonCorpus c, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(c);
        var bytes = CanonicalJson(c);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return c with
        {
            CorpusHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CanonCorpus c, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(c);
        if (string.IsNullOrEmpty(c.CorpusHashBlake2b)) return false;
        if (string.IsNullOrEmpty(c.SignatureHex)) return false;
        if (c.Entries.IsDefault || c.Links.IsDefault) return false;
        var bytes = CanonicalJson(c);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.CorpusHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + c.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
