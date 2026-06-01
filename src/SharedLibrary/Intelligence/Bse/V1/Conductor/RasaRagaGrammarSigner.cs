// Bharat Cinema OS · N6 sub-step N6.2 · RasaRagaGrammarSigner.
//
// Hosts CanonicalBodyV0 — the brother-locked v0 grammar body
// covering exactly the 8 N5-canonical rasa axes. NES signer.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bse.V1.Conductor;

public static class RasaRagaGrammarSigner
{
    public const string Ns = "cinema.bse.grammar";

    /// <summary>
    /// Brother-locked v0 grammar body. JSON array of 8 entries
    /// (one per N5 canonical rasa, ordinal-sorted by rasa name).
    /// MUST not change without bumping SchemaTag.
    /// </summary>
    public const string CanonicalBodyV0 =
        "[" +
        "{\"rasa\":\"adbhuta\",\"raga\":\"Hamsadhwani\",\"tala\":\"Aditaal\",\"bpm\":80,\"vadiSemi\":67,\"notes\":\"60,62,64,67,69,72\"}," +
        "{\"rasa\":\"bhayanaka\",\"raga\":\"Marwa\",\"tala\":\"Jhaptaal\",\"bpm\":60,\"vadiSemi\":65,\"notes\":\"60,61,64,65,71,72\"}," +
        "{\"rasa\":\"bibhatsa\",\"raga\":\"Asavari\",\"tala\":\"Rupak\",\"bpm\":65,\"vadiSemi\":65,\"notes\":\"60,63,65,67,68,70,72\"}," +
        "{\"rasa\":\"hasya\",\"raga\":\"Khamaj\",\"tala\":\"Keherwa\",\"bpm\":105,\"vadiSemi\":65,\"notes\":\"60,62,64,65,67,69,70,72\"}," +
        "{\"rasa\":\"karuna\",\"raga\":\"Bhairavi\",\"tala\":\"Jhaptaal\",\"bpm\":48,\"vadiSemi\":65,\"notes\":\"60,61,63,65,67,68,70,72\"}," +
        "{\"rasa\":\"raudra\",\"raga\":\"Adana\",\"tala\":\"DhrupadChautaal\",\"bpm\":75,\"vadiSemi\":67,\"notes\":\"60,63,67,68,70,72\"}," +
        "{\"rasa\":\"shanta\",\"raga\":\"AhirBhairav\",\"tala\":\"Aditaal\",\"bpm\":54,\"vadiSemi\":65,\"notes\":\"60,61,64,65,67,69,70,72\"}," +
        "{\"rasa\":\"shringara\",\"raga\":\"Yaman\",\"tala\":\"Teentaal\",\"bpm\":66,\"vadiSemi\":64,\"notes\":\"60,62,64,66,67,69,71,72\"}" +
        "]";

    public sealed record RagaEntry(
        string Rasa, string Raga, string Tala, int Bpm, int VadiSemi, IReadOnlyList<int> Notes);

    public static RasaRagaGrammar Assemble(string bodyJson)
    {
        if (string.IsNullOrWhiteSpace(bodyJson))
            throw new InvalidOperationException(Reason("grammar-body-empty"));
        // Parse + structural validation.
        var entries = ParseEntries(bodyJson)
            ?? throw new InvalidOperationException(Reason("grammar-body-malformed"));
        if (entries.Count == 0)
            throw new InvalidOperationException(Reason("grammar-body-empty-array"));
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in entries)
        {
            if (string.IsNullOrEmpty(e.Rasa) || string.IsNullOrEmpty(e.Raga) ||
                string.IsNullOrEmpty(e.Tala) || e.Bpm <= 0 || e.VadiSemi < 0 ||
                e.Notes is null || e.Notes.Count == 0)
                throw new InvalidOperationException(Reason("grammar-entry-malformed"));
            if (!seen.Add(e.Rasa))
                throw new InvalidOperationException(Reason("grammar-duplicate-rasa"));
            var hasVadi = false;
            foreach (var note in e.Notes) if (note == e.VadiSemi) { hasVadi = true; break; }
            if (!hasVadi)
                throw new InvalidOperationException(Reason("grammar-vadi-not-in-note-set"));
        }
        return new RasaRagaGrammar(
            Schema:             RasaRagaGrammar.SchemaTag,
            GrammarBodyJson:    bodyJson,
            GrammarHashBlake2b: "",
            SignatureHex:       "");
    }

    private static byte[] CanonicalJson(RasaRagaGrammar r)
    {
        var stripped = r with { GrammarHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented        = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy  = null,
            NumberHandling       = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static RasaRagaGrammar Sign(RasaRagaGrammar r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            GrammarHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RasaRagaGrammar r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.GrammarHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))       return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.GrammarHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    /// <summary>Parses grammar body to entries. Returns null on malformed JSON.</summary>
    public static IReadOnlyList<RagaEntry>? ParseEntries(string bodyJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(bodyJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;
            var list = new List<RagaEntry>();
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                var notesStr = e.GetProperty("notes").GetString() ?? "";
                var parts = notesStr.Split(',', StringSplitOptions.RemoveEmptyEntries);
                var notes = new int[parts.Length];
                for (var i = 0; i < parts.Length; i++)
                    notes[i] = int.Parse(parts[i].Trim(), CultureInfo.InvariantCulture);
                list.Add(new RagaEntry(
                    Rasa:     e.GetProperty("rasa").GetString() ?? "",
                    Raga:     e.GetProperty("raga").GetString() ?? "",
                    Tala:     e.GetProperty("tala").GetString() ?? "",
                    Bpm:      e.GetProperty("bpm").GetInt32(),
                    VadiSemi: e.GetProperty("vadiSemi").GetInt32(),
                    Notes:    notes));
            }
            return list;
        }
        catch { return null; }
    }

    public static bool TryLookup(RasaRagaGrammar grammar, string rasa, out RagaEntry entry)
    {
        entry = default!;
        var entries = ParseEntries(grammar.GrammarBodyJson);
        if (entries is null) return false;
        for (var i = 0; i < entries.Count; i++)
        {
            if (string.Equals(entries[i].Rasa, rasa, StringComparison.Ordinal))
            {
                entry = entries[i];
                return true;
            }
        }
        return false;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
