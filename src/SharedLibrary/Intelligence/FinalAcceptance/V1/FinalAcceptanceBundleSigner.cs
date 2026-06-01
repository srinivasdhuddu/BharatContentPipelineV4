// E27 — Final 221-Receipt Acceptance signer.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.FinalAcceptance.V1;

public static class FinalAcceptanceBundleSigner
{
    public const string Ns = "cinema.final.221";

    public static FinalAcceptanceBundle Assemble(
        ImmutableArray<string> receiptHashes,
        string pillarsAttestationHash,
        string replayPublicationHash,
        string creatorTimelineHash,
        string selfJournalEntryHash,
        long acceptedAtMicros,
        bool allGatesGreen)
    {
        if (receiptHashes.IsDefault) throw new InvalidOperationException(Reason("receipt-hashes-default"));
        if (receiptHashes.Length != FinalAcceptanceBundle.CharterReceiptCount)
            throw new InvalidOperationException(Reason("receipt-count-not-221"));
        for (int i = 0; i < receiptHashes.Length; i++)
            if (string.IsNullOrEmpty(receiptHashes[i]))
                throw new InvalidOperationException(Reason("receipt-hash-empty"));
        if (string.IsNullOrEmpty(pillarsAttestationHash))
            throw new InvalidOperationException(Reason("pillars-attestation-hash-empty"));
        if (string.IsNullOrEmpty(replayPublicationHash))
            throw new InvalidOperationException(Reason("replay-publication-hash-empty"));
        if (string.IsNullOrEmpty(creatorTimelineHash))
            throw new InvalidOperationException(Reason("creator-timeline-hash-empty"));
        if (string.IsNullOrEmpty(selfJournalEntryHash))
            throw new InvalidOperationException(Reason("self-journal-entry-hash-empty"));
        if (acceptedAtMicros <= 0)
            throw new InvalidOperationException(Reason("accepted-at-non-positive"));
        if (!allGatesGreen)
            throw new InvalidOperationException(Reason("all-gates-green-false"));

        var sb = new StringBuilder();
        sb.Append("cinema.final.221.merkle:").Append(receiptHashes.Length);
        foreach (var h in receiptHashes) sb.Append('|').Append(h);
        var merkle = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);

        return new FinalAcceptanceBundle(
            FinalAcceptanceBundle.SchemaTag,
            receiptHashes.Length, receiptHashes,
            Convert.ToHexString(merkle.Digest),
            pillarsAttestationHash, replayPublicationHash,
            creatorTimelineHash, selfJournalEntryHash,
            acceptedAtMicros, allGatesGreen, "", "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(FinalAcceptanceBundle r)
    {
        var stripped = r with { AcceptanceHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static FinalAcceptanceBundle Sign(FinalAcceptanceBundle r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (!r.AllGatesGreen)
            throw new InvalidOperationException(Reason("all-gates-green-false"));
        if (r.TotalReceipts != FinalAcceptanceBundle.CharterReceiptCount)
            throw new InvalidOperationException(Reason("receipt-count-not-221"));
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            AcceptanceHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(FinalAcceptanceBundle r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (!r.AllGatesGreen) return false;
        if (r.TotalReceipts != FinalAcceptanceBundle.CharterReceiptCount) return false;
        if (string.IsNullOrEmpty(r.AcceptanceHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.AcceptanceHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
