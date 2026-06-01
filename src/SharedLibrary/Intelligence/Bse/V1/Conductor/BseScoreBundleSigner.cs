// Bharat Cinema OS · N6 sub-step N6.4 · BseScoreBundleSigner.
//
// NES signer + score-events CSV grammar validator.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bse.V1.Conductor;

public static class BseScoreBundleSigner
{
    public const string Ns = "cinema.bse.score";

    public const string RoleVadi    = "vadi";
    public const string RolePassage = "passage";

    public static BseScoreBundle Assemble(
        string sceneNodeId,
        string tasteHashBlake2b,
        string attentionHashBlake2b,
        string beatsHashBlake2b,
        string grammarHashBlake2b,
        long   seed,
        string dominantRasa,
        string ragaUsed,
        string talaUsed,
        int    tempoBpm,
        string scoreEventsCanonicalCsv)
    {
        if (string.IsNullOrWhiteSpace(sceneNodeId))         throw new InvalidOperationException(Reason("scene-node-id-empty"));
        if (string.IsNullOrEmpty(tasteHashBlake2b))         throw new InvalidOperationException(Reason("taste-hash-empty"));
        if (string.IsNullOrEmpty(attentionHashBlake2b))     throw new InvalidOperationException(Reason("attention-hash-empty"));
        if (string.IsNullOrEmpty(beatsHashBlake2b))         throw new InvalidOperationException(Reason("beats-hash-empty"));
        if (string.IsNullOrEmpty(grammarHashBlake2b))       throw new InvalidOperationException(Reason("grammar-hash-empty"));
        if (string.IsNullOrWhiteSpace(dominantRasa))        throw new InvalidOperationException(Reason("dominant-rasa-empty"));
        if (string.IsNullOrWhiteSpace(ragaUsed))            throw new InvalidOperationException(Reason("raga-used-empty"));
        if (string.IsNullOrWhiteSpace(talaUsed))            throw new InvalidOperationException(Reason("tala-used-empty"));
        if (tempoBpm <= 0)                                  throw new InvalidOperationException(Reason("tempo-bpm-non-positive"));
        if (scoreEventsCanonicalCsv is null)                throw new InvalidOperationException(Reason("score-events-null"));
        if (!TryParseEvents(scoreEventsCanonicalCsv, out _))
            throw new InvalidOperationException(Reason("score-events-malformed"));

        return new BseScoreBundle(
            Schema:                  BseScoreBundle.SchemaTag,
            SceneNodeId:             sceneNodeId,
            TasteHashBlake2b:        tasteHashBlake2b,
            AttentionHashBlake2b:    attentionHashBlake2b,
            BeatsHashBlake2b:        beatsHashBlake2b,
            GrammarHashBlake2b:      grammarHashBlake2b,
            Seed:                    seed,
            DominantRasa:            dominantRasa,
            RagaUsed:                ragaUsed,
            TalaUsed:                talaUsed,
            TempoBpm:                tempoBpm,
            ScoreEventsCanonicalCsv: scoreEventsCanonicalCsv,
            BundleHashBlake2b:       "",
            SignatureHex:            "");
    }

    private static byte[] CanonicalJson(BseScoreBundle r)
    {
        var stripped = r with { BundleHashBlake2b = "", SignatureHex = "" };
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

    public static BseScoreBundle Sign(BseScoreBundle r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            BundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(BseScoreBundle r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.BundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))      return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    /// <summary>
    /// Parses canonical events CSV into ordered list. Format per event:
    /// `tickMilli:semitone:role:durMilli`, joined by `;`. Empty string → empty list.
    /// </summary>
    public static bool TryParseEvents(string csv, out IReadOnlyList<BseScoreEvent> events)
    {
        events = Array.Empty<BseScoreEvent>();
        if (csv.Length == 0) { events = Array.Empty<BseScoreEvent>(); return true; }
        var parts = csv.Split(';', StringSplitOptions.RemoveEmptyEntries);
        var list = new List<BseScoreEvent>(parts.Length);
        for (var i = 0; i < parts.Length; i++)
        {
            var seg = parts[i].Split(':');
            if (seg.Length != 4) return false;
            if (!int.TryParse(seg[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var tick)) return false;
            if (!int.TryParse(seg[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var semi)) return false;
            var role = seg[2];
            if (role != RoleVadi && role != RolePassage) return false;
            if (!int.TryParse(seg[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var dur)) return false;
            if (tick < 0 || dur <= 0) return false;
            list.Add(new BseScoreEvent(tick, semi, role, dur));
        }
        events = list;
        return true;
    }

    public static string CanonicaliseEvents(IEnumerable<BseScoreEvent> events)
    {
        var list = new List<BseScoreEvent>(events);
        list.Sort((a, b) =>
        {
            var c = a.StartTickMilli.CompareTo(b.StartTickMilli);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.Role, b.Role);
            if (c != 0) return c;
            return a.Semitone.CompareTo(b.Semitone);
        });
        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < list.Count; i++)
        {
            if (i > 0) sb.Append(';');
            sb.Append(list[i].StartTickMilli.ToString(CultureInfo.InvariantCulture)).Append(':');
            sb.Append(list[i].Semitone.ToString(CultureInfo.InvariantCulture)).Append(':');
            sb.Append(list[i].Role).Append(':');
            sb.Append(list[i].DurationMilli.ToString(CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
