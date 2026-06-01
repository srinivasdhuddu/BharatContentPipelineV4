// Bharat Cinema OS · E22 — Provenance link + chain signers.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Prov.V1;

public static class ProvenanceLinkSigner
{
    public const string Ns = "cinema.prov.link";

    public static ProvenanceLink Assemble(int linkIndex, string stageTag, string payloadHashBlake2b, string previousLinkHashBlake2b)
    {
        if (linkIndex < 0) throw new InvalidOperationException(Reason("link-index-negative"));
        if (string.IsNullOrWhiteSpace(stageTag)) throw new InvalidOperationException(Reason("stage-tag-empty"));
        if (string.IsNullOrEmpty(payloadHashBlake2b)) throw new InvalidOperationException(Reason("payload-hash-empty"));
        if (linkIndex == 0 && !string.IsNullOrEmpty(previousLinkHashBlake2b))
            throw new InvalidOperationException(Reason("genesis-prev-non-empty"));
        if (linkIndex > 0 && string.IsNullOrEmpty(previousLinkHashBlake2b))
            throw new InvalidOperationException(Reason("non-genesis-prev-empty"));

        return new ProvenanceLink(
            ProvenanceLink.SchemaTag,
            linkIndex,
            stageTag,
            payloadHashBlake2b,
            previousLinkHashBlake2b ?? "",
            "",
            "");
    }

    private static byte[] CanonicalJson(ProvenanceLink r)
    {
        var stripped = r with { LinkHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
            JsonSerializer.Serialize(w, stripped, new JsonSerializerOptions
            { WriteIndented = false, PropertyNamingPolicy = null, DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict });
        return ms.ToArray();
    }

    public static ProvenanceLink Sign(ProvenanceLink r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            LinkHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ProvenanceLink r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.LinkHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.LinkHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string d) => $"{Ns}|{d}";
}

public static class ProvenanceChainSigner
{
    public const string Ns = "cinema.prov.chain";

    public static ProvenanceChainReceipt Assemble(string jobId, ImmutableArray<ProvenanceLink> links)
    {
        if (string.IsNullOrWhiteSpace(jobId)) throw new InvalidOperationException(Reason("job-id-empty"));
        if (links.IsDefault) throw new InvalidOperationException(Reason("links-default"));
        if (links.IsEmpty) throw new InvalidOperationException(Reason("links-empty"));

        for (int i = 0; i < links.Length; i++)
        {
            var lnk = links[i];
            if (string.IsNullOrEmpty(lnk.LinkHashBlake2b) || string.IsNullOrEmpty(lnk.SignatureHex))
                throw new InvalidOperationException(Reason("link-unsigned"));
            if (lnk.LinkIndex != i) throw new InvalidOperationException(Reason("link-index-non-sequential"));
            string expectedPrev = i == 0 ? "" : links[i - 1].LinkHashBlake2b;
            if (!string.Equals(lnk.PreviousLinkHashBlake2b, expectedPrev, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(Reason("link-prev-mismatch"));
        }

        // Merkle root over link hashes (deterministic concatenation hash).
        var sb = new StringBuilder();
        sb.Append("cinema.prov.chain.merkle:").Append(links.Length).Append('|');
        for (int i = 0; i < links.Length; i++)
        {
            if (i > 0) sb.Append('|');
            sb.Append(links[i].LinkHashBlake2b);
        }
        var merkle = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);

        return new ProvenanceChainReceipt(
            ProvenanceChainReceipt.SchemaTag,
            jobId,
            links,
            Convert.ToHexString(merkle.Digest),
            "",
            "");
    }

    private static byte[] CanonicalJson(ProvenanceChainReceipt r)
    {
        var stripped = r with { ChainHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
            JsonSerializer.Serialize(w, stripped, new JsonSerializerOptions
            { WriteIndented = false, PropertyNamingPolicy = null, DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict });
        return ms.ToArray();
    }

    public static ProvenanceChainReceipt Sign(ProvenanceChainReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ChainHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ProvenanceChainReceipt r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.ChainHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ChainHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string d) => $"{Ns}|{d}";
}
