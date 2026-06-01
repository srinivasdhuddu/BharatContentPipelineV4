// Bharat Cinema OS · E32 — Sense of Self journal signers.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.SelfJournal.V1;

public static class SelfJournalEntrySigner
{
    public const string Ns = "cinema.self.journal.entry";

    public static SelfJournalEntry Assemble(
        int entryIndex, long entryAtMicros, string storyReceiptHash,
        string moodTag, string learned, string regret, string wouldDo,
        string previousEntryHash)
    {
        if (entryIndex < 0) throw new InvalidOperationException(Reason("entry-index-negative"));
        if (entryAtMicros <= 0) throw new InvalidOperationException(Reason("entry-at-non-positive"));
        if (string.IsNullOrEmpty(storyReceiptHash)) throw new InvalidOperationException(Reason("story-receipt-hash-empty"));
        if (string.IsNullOrWhiteSpace(moodTag)) throw new InvalidOperationException(Reason("mood-tag-empty"));
        if (learned is null) throw new InvalidOperationException(Reason("learned-null"));
        if (regret is null) throw new InvalidOperationException(Reason("regret-null"));
        if (wouldDo is null) throw new InvalidOperationException(Reason("would-do-null"));
        if (previousEntryHash is null) throw new InvalidOperationException(Reason("previous-entry-hash-null"));
        if (entryIndex == 0 && previousEntryHash.Length != 0)
            throw new InvalidOperationException(Reason("genesis-previous-non-empty"));
        if (entryIndex > 0 && previousEntryHash.Length == 0)
            throw new InvalidOperationException(Reason("non-genesis-previous-empty"));

        return new SelfJournalEntry(
            SelfJournalEntry.SchemaTag,
            entryIndex, entryAtMicros, storyReceiptHash,
            moodTag, learned, regret, wouldDo,
            previousEntryHash, "", "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(SelfJournalEntry r)
    {
        var stripped = r with { EntryHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static SelfJournalEntry Sign(SelfJournalEntry r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            EntryHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(SelfJournalEntry r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.EntryHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.EntryHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

public static class SelfJournalSigner
{
    public const string Ns = "cinema.self.journal";

    public static SelfJournalReceipt Assemble(string ownerId, ImmutableArray<SelfJournalEntry> entries)
    {
        if (string.IsNullOrWhiteSpace(ownerId)) throw new InvalidOperationException(Reason("owner-id-empty"));
        if (entries.IsDefault) throw new InvalidOperationException(Reason("entries-default"));
        if (entries.IsEmpty) throw new InvalidOperationException(Reason("entries-empty"));

        for (int i = 0; i < entries.Length; i++)
        {
            var e = entries[i];
            if (string.IsNullOrEmpty(e.EntryHashBlake2b) || string.IsNullOrEmpty(e.SignatureHex))
                throw new InvalidOperationException(Reason("entry-unsigned"));
            if (e.EntryIndex != i)
                throw new InvalidOperationException(Reason("entry-index-non-sequential"));
            if (i == 0)
            {
                if (e.PreviousEntryHashBlake2b.Length != 0)
                    throw new InvalidOperationException(Reason("genesis-previous-non-empty"));
            }
            else
            {
                if (!string.Equals(e.PreviousEntryHashBlake2b, entries[i - 1].EntryHashBlake2b, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(Reason("entry-previous-mismatch"));
            }
        }

        var sb = new StringBuilder();
        sb.Append("cinema.self.journal.root:").Append(entries.Length).Append('|');
        for (int i = 0; i < entries.Length; i++)
        {
            if (i > 0) sb.Append('|');
            sb.Append(entries[i].EntryHashBlake2b);
        }
        var root = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);

        return new SelfJournalReceipt(
            SelfJournalReceipt.SchemaTag,
            ownerId, entries, Convert.ToHexString(root.Digest), "", "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(SelfJournalReceipt r)
    {
        var stripped = r with { JournalHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static SelfJournalReceipt Sign(SelfJournalReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            JournalHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(SelfJournalReceipt r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.JournalHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.JournalHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
