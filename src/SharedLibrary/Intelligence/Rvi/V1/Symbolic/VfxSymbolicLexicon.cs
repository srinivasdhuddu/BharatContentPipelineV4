// Bharat Cinema OS · Tier 6.3 — VFX Symbolic Lexicon entry & manifest.
// 17 NativityLanes × 3 VfxSymbolCodes = 51 entries. Each entry binds
// a (lane, symbol) tuple to a per-culture BaseStrength + triggering
// ENS axis ordinal + ActivationThreshold. Signed Blake2b/RSA.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Rvi.V1.Symbolic;

/// <summary>
/// One symbol entry in the lexicon. EmotionTriggerAxisOrdinal ∈ {1..8}
/// (1=Tension,2=Divinity,3=Grief,4=Intimacy,5=Awe,6=Fear,7=Hope,8=WarPressure).
/// </summary>
public sealed record VfxSymbolEntry(
    NativityLane Lane,
    int LaneOrdinal,
    VfxSymbolCode Symbol,
    int SymbolOrdinal,
    string SymbolTag,
    int EmotionTriggerAxisOrdinal,
    double BaseStrength,
    double ActivationThreshold)
{
    public const string SchemaTag = "cinema.rvi.symbolic.entry.v1";
}

public sealed record VfxSymbolicLexicon(
    string Schema,
    int EntryCount,
    IReadOnlyList<VfxSymbolEntry> Entries,
    string ManifestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rvi.symbolic.lexicon.v1";
    public const int ExpectedEntryCount = 51; // 17 lanes × 3 symbols
}

public static class VfxSymbolicLexiconSigner
{
    public const string Ns = "cinema.rvi.symbolic.lexicon";

    /// <summary>Canonical Bharat-first symbol pack: per-lane base strengths tuned
    /// from a single deterministic curve (no random, no LLM). reactivity rises with
    /// (laneOrdinal - 9)*0.01 around N12 EnglishIN as cultural-neutral anchor.</summary>
    public static VfxSymbolicLexicon MintCanonical()
    {
        var entries = new List<VfxSymbolEntry>(VfxSymbolicLexicon.ExpectedEntryCount);
        foreach (var lane in Enum.GetValues<NativityLane>().OrderBy(l => (int)l))
        {
            int laneOrd = (int)lane;
            // per-lane micro-modulation; stays within [0.20, 0.80]
            double laneBias = (laneOrd - 9) * 0.005;
            entries.Add(BuildEntry(lane, laneOrd, VfxSymbolCode.DivineHalo,  axis: 2, baseStrength: Clamp01(0.45 + laneBias), threshold: 0.30));
            entries.Add(BuildEntry(lane, laneOrd, VfxSymbolCode.SacredFlame, axis: 5, baseStrength: Clamp01(0.40 + laneBias), threshold: 0.40));
            entries.Add(BuildEntry(lane, laneOrd, VfxSymbolCode.WrathStorm,  axis: 8, baseStrength: Clamp01(0.55 + laneBias), threshold: 0.50));
        }
        if (entries.Count != VfxSymbolicLexicon.ExpectedEntryCount)
            throw new InvalidOperationException(Reason("entry-count-mismatch:" + entries.Count));
        return new VfxSymbolicLexicon(VfxSymbolicLexicon.SchemaTag, entries.Count, entries, "", "");
    }

    private static VfxSymbolEntry BuildEntry(NativityLane lane, int laneOrd, VfxSymbolCode sym, int axis, double baseStrength, double threshold) =>
        new(lane, laneOrd, sym, (int)sym, sym.Tag(), axis, baseStrength, threshold);

    public static VfxSymbolicLexicon Sign(VfxSymbolicLexicon lex, BigInteger d, BigInteger eExp, BigInteger n)
    {
        Validate(lex);
        var bytes = Canonical(lex);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return lex with
        {
            ManifestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(VfxSymbolicLexicon lex, BigInteger eExp, BigInteger n)
    {
        if (lex is null) return false;
        if (string.IsNullOrEmpty(lex.ManifestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(lex.SignatureHex)) return false;
        try { Validate(lex); } catch { return false; }
        var bytes = Canonical(lex);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), lex.ManifestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + lex.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static void Validate(VfxSymbolicLexicon lex)
    {
        ArgumentNullException.ThrowIfNull(lex);
        if (lex.Schema != VfxSymbolicLexicon.SchemaTag) throw new InvalidOperationException(Reason("schema-mismatch"));
        if (lex.Entries is null) throw new InvalidOperationException(Reason("entries-null"));
        if (lex.EntryCount != VfxSymbolicLexicon.ExpectedEntryCount) throw new InvalidOperationException(Reason("entry-count-not-51"));
        if (lex.Entries.Count != lex.EntryCount) throw new InvalidOperationException(Reason("entry-list-len-mismatch"));
        // ordinal-ascending by (laneOrdinal, symbolOrdinal)
        for (int i = 1; i < lex.Entries.Count; i++)
        {
            var a = lex.Entries[i - 1]; var b = lex.Entries[i];
            int cmp = a.LaneOrdinal.CompareTo(b.LaneOrdinal);
            if (cmp == 0) cmp = a.SymbolOrdinal.CompareTo(b.SymbolOrdinal);
            if (cmp >= 0) throw new InvalidOperationException(Reason("entries-not-strictly-ascending"));
        }
        foreach (var e in lex.Entries)
        {
            if (e.LaneOrdinal != (int)e.Lane) throw new InvalidOperationException(Reason("lane-ordinal-mismatch"));
            if (e.SymbolOrdinal != (int)e.Symbol) throw new InvalidOperationException(Reason("symbol-ordinal-mismatch"));
            if (!string.Equals(e.SymbolTag, e.Symbol.Tag(), StringComparison.Ordinal))
                throw new InvalidOperationException(Reason("symbol-tag-mismatch"));
            if (e.EmotionTriggerAxisOrdinal < 1 || e.EmotionTriggerAxisOrdinal > 8)
                throw new InvalidOperationException(Reason("axis-ordinal-oor"));
            if (!double.IsFinite(e.BaseStrength) || e.BaseStrength < 0.0 || e.BaseStrength > 1.0)
                throw new InvalidOperationException(Reason("base-strength-oor"));
            if (!double.IsFinite(e.ActivationThreshold) || e.ActivationThreshold < 0.0 || e.ActivationThreshold > 1.0)
                throw new InvalidOperationException(Reason("threshold-oor"));
        }
    }

    private static byte[] Canonical(VfxSymbolicLexicon lex)
    {
        var stripped = lex with { ManifestHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteNumber("entryCount", stripped.EntryCount);
            w.WriteStartArray("entries");
            foreach (var e in stripped.Entries)
            {
                w.WriteStartObject();
                w.WriteNumber("laneOrdinal", e.LaneOrdinal);
                w.WriteNumber("symbolOrdinal", e.SymbolOrdinal);
                w.WriteString("symbolTag", e.SymbolTag);
                w.WriteNumber("axisOrdinal", e.EmotionTriggerAxisOrdinal);
                w.WriteString("baseStrength", e.BaseStrength.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("threshold", e.ActivationThreshold.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static double Clamp01(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
