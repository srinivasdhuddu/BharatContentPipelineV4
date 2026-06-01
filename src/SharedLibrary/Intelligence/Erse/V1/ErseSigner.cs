// E49 — ERSE signers. CIL #1..#5 echoed in Ns.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Erse.V1;

public static class ErseProposalSigner
{
    public const string Ns = "cinema.erse.proposal";

    public static ErseProposal Assemble(
        int beatIndex, ErseVariantAxis axis, string variantTag,
        string seedHash, int scoreThousandths)
    {
        if (beatIndex < 0) throw new InvalidOperationException(Reason("beat-index-negative"));
        if (string.IsNullOrWhiteSpace(variantTag)) throw new InvalidOperationException(Reason("variant-tag-empty"));
        if (string.IsNullOrEmpty(seedHash)) throw new InvalidOperationException(Reason("seed-hash-empty"));
        if (scoreThousandths < 0 || scoreThousandths > 1000)
            throw new InvalidOperationException(Reason("score-thousandths-out-of-range"));
        return new ErseProposal(
            ErseProposal.SchemaTag, beatIndex, axis, variantTag, seedHash,
            scoreThousandths, NeverGatesDeterminism: true, "", "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(ErseProposal r)
    {
        var stripped = r with { ProposalHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static ErseProposal Sign(ErseProposal r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (!r.NeverGatesDeterminism)
            throw new InvalidOperationException(Reason("never-gates-determinism-false"));
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ProposalHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ErseProposal r, BigInteger eExp, BigInteger n)
    {
        if (r is null || !r.NeverGatesDeterminism) return false;
        if (string.IsNullOrEmpty(r.ProposalHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ProposalHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

public static class ErseProposalBundleSigner
{
    public const string Ns = "cinema.erse.bundle";

    public static ErseProposalBundle Assemble(
        string jobId, int beatIndex, ImmutableArray<ErseProposal> proposals,
        BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(jobId)) throw new InvalidOperationException(Reason("job-id-empty"));
        if (beatIndex < 0) throw new InvalidOperationException(Reason("beat-index-negative"));
        if (proposals.IsDefault) throw new InvalidOperationException(Reason("proposals-default"));
        if (proposals.IsEmpty) throw new InvalidOperationException(Reason("proposals-empty"));

        var axes = new HashSet<ErseVariantAxis>();
        foreach (var p in proposals)
        {
            if (!ErseProposalSigner.Verify(p, eExp, n))
                throw new InvalidOperationException(Reason("proposal-unsigned"));
            if (!p.NeverGatesDeterminism)
                throw new InvalidOperationException(Reason("proposal-gates-determinism"));
            if (p.BeatIndex != beatIndex)
                throw new InvalidOperationException(Reason("proposal-beat-index-mismatch"));
            if (!axes.Add(p.Axis))
                throw new InvalidOperationException(Reason("proposal-axis-duplicate"));
        }

        var sb = new StringBuilder();
        sb.Append("cinema.erse.bundle.merkle:").Append(proposals.Length);
        foreach (var p in proposals) sb.Append('|').Append(p.ProposalHashBlake2b);
        var merkle = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);

        return new ErseProposalBundle(
            ErseProposalBundle.SchemaTag, jobId, beatIndex, proposals,
            Convert.ToHexString(merkle.Digest), "", "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(ErseProposalBundle r)
    {
        var stripped = r with { BundleHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static ErseProposalBundle Sign(ErseProposalBundle r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            BundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ErseProposalBundle r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.BundleHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
