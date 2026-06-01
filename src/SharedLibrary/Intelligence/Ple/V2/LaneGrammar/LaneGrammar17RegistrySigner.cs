// Bharat Cinema OS · Tier 6.20 — Performance-Grammar 17-Lane Registry.
//
// Closes the D11 substitution debt at the *contract* level.
//
// D11 said: "17 nativity grammars are one grammar with a switch".
// Tier 6.20 ships a single signed registry with all 17 lanes locked
// independently for the 5 D11 performance axes:
//
//     GestureRhythm        ∈ [0,1]
//     EyeContactNorm       ∈ [0,1]
//     SilenceBehaviour     ∈ [0,1]
//     DevotionalIntensity  ∈ [0,1]
//     CinematicTiming      ∈ [0,1]
//
// Per-lane values are reference-grounded (not learned) — vow-8 honest
// disclosure: a corpus-learned grammar can swap in BEHIND the same
// signed receipt shape (LaneGrammarEntry / LaneGrammar17Registry) with
// zero kernel / consumer change.
//
// Law-15 additive. Does NOT touch:
//   src/SharedLibrary/Intelligence/Ple/V1/PleN1TeluguGrammarLock.cs
//   src/SharedLibrary/Intelligence/Ple/V1/PleGrammarRuleCanon.cs
//   src/SharedLibrary/Intelligence/Ple/V1/PleGrammarAuditPacket.cs
//
// Reason-trace Ns "cinema.ple.lane-grammar.registry".

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ple.V2.LaneGrammar;

// ── one row ─────────────────────────────────────────────────────────
public sealed record LaneGrammarEntry(
    NativityLane Lane,
    int          LaneOrdinal,
    string       LaneTag,
    double       GestureRhythm,
    double       EyeContactNorm,
    double       SilenceBehaviour,
    double       DevotionalIntensity,
    double       CinematicTiming,
    string       EntryHashBlake2b)
{
    public const string SchemaTag = "cinema.ple.lane-grammar.entry.v1";
    public const double AxisMin   = 0.0;
    public const double AxisMax   = 1.0;
}

// ── registry envelope ───────────────────────────────────────────────
public sealed record LaneGrammar17Registry(
    string                            Schema,
    int                               EntryCount,
    string                            EntriesMerkleBlake2b,
    ImmutableArray<LaneGrammarEntry>  Entries,
    string                            RegistryHashBlake2b,
    string                            SignatureHex)
{
    public const string SchemaTag    = "cinema.ple.lane-grammar.registry.v1";
    public const int    ExpectedRows = 17;
}

public static class LaneGrammar17RegistrySigner
{
    public const string Ns = "cinema.ple.lane-grammar.registry";

    // ─── 17 locked rows (reference-grounded, NOT learned) ────────────
    //
    // N01 Telugu values are verbatim the D-D11 PleN1TeluguGrammarLock
    // anchor (slow narrator-led pacing / wide pauses / devotional
    // anchor at T2+T7 reference set).
    //
    // The other 16 are first-pass reference-grounded estimates from
    // dominant cinema-traditions on those lanes; corpus-learned values
    // will swap in behind this same signed shape under a future epic.
    private static readonly IReadOnlyList<(NativityLane lane, string tag,
                                           double gesture, double eye,
                                           double silence, double devotion,
                                           double timing)> LockedRows = new[]
    {
        // N01 Telugu — D-D11 anchor (verbatim from PleN1TeluguGrammarLock)
        (NativityLane.N01Telugu,    "N1-telugu",      0.40, 0.55, 0.70, 0.85, 0.30),
        // N02 Hindi — Bollywood mainstream pacing, broad gesture, mid devotion
        (NativityLane.N02Hindi,     "N2-hindi",       0.55, 0.60, 0.40, 0.55, 0.50),
        // N03 Tamil — emphatic gesture, strong eye-line, fast cinematic timing
        (NativityLane.N03Tamil,     "N3-tamil",       0.65, 0.70, 0.45, 0.60, 0.60),
        // N04 Kannada — moderate, narrator-led, mid silence
        (NativityLane.N04Kannada,   "N4-kannada",     0.45, 0.55, 0.55, 0.55, 0.40),
        // N05 Malayalam — quiet, naturalist, slow timing, low devotion (parallel cinema)
        (NativityLane.N05Malayalam, "N5-malayalam",   0.30, 0.65, 0.75, 0.35, 0.25),
        // N06 Marathi — restrained gesture, theatre-eye, moderate timing
        (NativityLane.N06Marathi,   "N6-marathi",     0.40, 0.65, 0.55, 0.50, 0.40),
        // N07 Bengali — slow contemplative (Ray legacy), wide silence
        (NativityLane.N07Bengali,   "N7-bengali",     0.35, 0.55, 0.70, 0.50, 0.25),
        // N08 Gujarati — broad gesture, festival-bright, fast timing
        (NativityLane.N08Gujarati,  "N8-gujarati",    0.55, 0.55, 0.35, 0.55, 0.55),
        // N09 Punjabi — kinetic, eye-direct, low silence, fast
        (NativityLane.N09Punjabi,   "N9-punjabi",     0.70, 0.65, 0.30, 0.45, 0.65),
        // N10 Odia — devotional anchor (Jagannath), narrator-led
        (NativityLane.N10Odia,      "N10-odia",       0.40, 0.50, 0.65, 0.75, 0.30),
        // N11 Assamese — soft, contemplative
        (NativityLane.N11Assamese,  "N11-assamese",   0.35, 0.55, 0.65, 0.50, 0.30),
        // N12 English-IN — sober realist, low devotion, fast
        (NativityLane.N12EnglishIN, "N12-english-in", 0.45, 0.65, 0.40, 0.20, 0.60),
        // N13 Sanskrit — ritual register, highest devotion, slowest timing
        (NativityLane.N13Sanskrit,  "N13-sanskrit",   0.30, 0.50, 0.80, 0.95, 0.20),
        // N14 Urdu — adab, restrained gesture, contemplative pause
        (NativityLane.N14Urdu,      "N14-urdu",       0.35, 0.60, 0.70, 0.65, 0.35),
        // N15 Bhojpuri — earthy, broad gesture, festival energy
        (NativityLane.N15Bhojpuri,  "N15-bhojpuri",   0.65, 0.60, 0.35, 0.55, 0.55),
        // N16 Sinhala — slow, contemplative, devotional
        (NativityLane.N16Sinhala,   "N16-sinhala",    0.35, 0.55, 0.70, 0.70, 0.30),
        // N17 Nepali — moderate, mountain-paced, mid devotion
        (NativityLane.N17Nepali,    "N17-nepali",     0.40, 0.55, 0.65, 0.60, 0.35),
    };

    public static LaneGrammar17Registry MintLocked(BigInteger d, BigInteger eExp, BigInteger n)
    {
        var rows = new List<LaneGrammarEntry>(LockedRows.Count);
        foreach (var r in LockedRows)
        {
            rows.Add(BuildRow(
                lane:                r.lane,
                laneTag:             r.tag,
                gestureRhythm:       r.gesture,
                eyeContactNorm:      r.eye,
                silenceBehaviour:    r.silence,
                devotionalIntensity: r.devotion,
                cinematicTiming:     r.timing));
        }
        return Mint(rows, d, eExp, n);
    }

    public static LaneGrammarEntry BuildRow(
        NativityLane lane,
        string       laneTag,
        double       gestureRhythm,
        double       eyeContactNorm,
        double       silenceBehaviour,
        double       devotionalIntensity,
        double       cinematicTiming)
    {
        if (!Enum.IsDefined(typeof(NativityLane), lane))
            throw new InvalidOperationException(Reason($"lane-undef|{(int)lane}"));
        if (string.IsNullOrWhiteSpace(laneTag))
            throw new InvalidOperationException(Reason("lane-tag-blank"));
        AssertAxis(gestureRhythm,       "gesture-rhythm");
        AssertAxis(eyeContactNorm,      "eye-contact-norm");
        AssertAxis(silenceBehaviour,    "silence-behaviour");
        AssertAxis(devotionalIntensity, "devotional-intensity");
        AssertAxis(cinematicTiming,     "cinematic-timing");

        var draft = new LaneGrammarEntry(
            Lane:                lane,
            LaneOrdinal:         (int)lane,
            LaneTag:             laneTag,
            GestureRhythm:       gestureRhythm,
            EyeContactNorm:      eyeContactNorm,
            SilenceBehaviour:    silenceBehaviour,
            DevotionalIntensity: devotionalIntensity,
            CinematicTiming:     cinematicTiming,
            EntryHashBlake2b:    "");
        return draft with { EntryHashBlake2b = ComputeEntryHash(draft) };
    }

    public static LaneGrammar17Registry Mint(
        IReadOnlyList<LaneGrammarEntry> rows, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count != LaneGrammar17Registry.ExpectedRows)
            throw new InvalidOperationException(Reason($"row-count|{rows.Count}|expected={LaneGrammar17Registry.ExpectedRows}"));

        int prev = 0;
        var built = new List<LaneGrammarEntry>(rows.Count);
        foreach (var raw in rows)
        {
            ArgumentNullException.ThrowIfNull(raw);
            if (raw.LaneOrdinal != (int)raw.Lane)
                throw new InvalidOperationException(Reason($"lane-ordinal-mismatch|{raw.LaneOrdinal}|enum={(int)raw.Lane}"));
            if (raw.LaneOrdinal <= prev)
                throw new InvalidOperationException(Reason($"rows-not-strict-asc|{raw.LaneOrdinal}"));
            prev = raw.LaneOrdinal;
            var fresh = raw with { EntryHashBlake2b = "" };
            built.Add(raw with { EntryHashBlake2b = ComputeEntryHash(fresh) });
        }

        var merkle = ComputeMerkle(built);
        var draft  = new LaneGrammar17Registry(
            Schema:               LaneGrammar17Registry.SchemaTag,
            EntryCount:           built.Count,
            EntriesMerkleBlake2b: merkle,
            Entries:              built.ToImmutableArray(),
            RegistryHashBlake2b:  "",
            SignatureHex:         "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            RegistryHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(LaneGrammar17Registry r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != LaneGrammar17Registry.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.RegistryHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        if (r.Entries.IsDefault || r.Entries.Length != LaneGrammar17Registry.ExpectedRows) return false;
        if (r.EntryCount != r.Entries.Length) return false;

        int prev = 0;
        foreach (var e in r.Entries)
        {
            if (e is null) return false;
            if (!Enum.IsDefined(typeof(NativityLane), e.Lane)) return false;
            if (e.LaneOrdinal != (int)e.Lane) return false;
            if (e.LaneOrdinal <= prev) return false;
            prev = e.LaneOrdinal;
            if (string.IsNullOrEmpty(e.EntryHashBlake2b)) return false;
            var fresh = e with { EntryHashBlake2b = "" };
            var recomputed = ComputeEntryHash(fresh);
            if (!string.Equals(recomputed, e.EntryHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
            if (!InRange(e.GestureRhythm)       ||
                !InRange(e.EyeContactNorm)      ||
                !InRange(e.SilenceBehaviour)    ||
                !InRange(e.DevotionalIntensity) ||
                !InRange(e.CinematicTiming))     return false;
        }
        var expectedMerkle = ComputeMerkle(r.Entries);
        if (!string.Equals(expectedMerkle, r.EntriesMerkleBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var draft = r with { RegistryHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.RegistryHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == msg;
    }

    /// <summary>Fail-closed lookup by NativityLane enum.</summary>
    public static LaneGrammarEntry Lookup(LaneGrammar17Registry r, NativityLane lane)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (!Enum.IsDefined(typeof(NativityLane), lane))
            throw new InvalidOperationException(Reason($"lookup-lane-undef|{(int)lane}"));
        if (r.Entries.IsDefault) throw new InvalidOperationException(Reason("registry-entries-default"));
        foreach (var e in r.Entries)
            if (e.Lane == lane) return e;
        throw new InvalidOperationException(Reason($"lane-not-in-registry|{lane}"));
    }

    // ── internals ───────────────────────────────────────────────────
    private static bool InRange(double v) =>
        v >= LaneGrammarEntry.AxisMin && v <= LaneGrammarEntry.AxisMax && !double.IsNaN(v) && !double.IsInfinity(v);

    private static void AssertAxis(double v, string axis)
    {
        if (!InRange(v))
            throw new InvalidOperationException(Reason($"{axis}-out-of-range|{v.ToString("F17", CultureInfo.InvariantCulture)}"));
    }

    private static string ComputeEntryHash(LaneGrammarEntry e)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",                LaneGrammarEntry.SchemaTag);
            w.WriteNumber("lane_ordinal",          e.LaneOrdinal);
            w.WriteString("lane_tag",              e.LaneTag);
            w.WriteString("gesture_rhythm",        e.GestureRhythm      .ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("eye_contact_norm",      e.EyeContactNorm     .ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("silence_behaviour",     e.SilenceBehaviour   .ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("devotional_intensity",  e.DevotionalIntensity.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("cinematic_timing",      e.CinematicTiming    .ToString("F17", CultureInfo.InvariantCulture));
            w.WriteEndObject();
        }
        var hash = Blake2bHash.Hash(ms.ToArray(), 32);
        return Convert.ToHexString(hash.Digest);
    }

    private static byte[] CanonicalJson(LaneGrammar17Registry r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",         r.Schema);
            w.WriteNumber("entry_count",    r.EntryCount);
            w.WriteString("entries_merkle", r.EntriesMerkleBlake2b);
            w.WriteStartArray("entries");
            foreach (var e in r.Entries)
            {
                w.WriteStartObject();
                w.WriteNumber("lane_ordinal", e.LaneOrdinal);
                w.WriteString("entry_hash",   e.EntryHashBlake2b);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static string ComputeMerkle(IReadOnlyList<LaneGrammarEntry> rows)
    {
        var level = rows.Select(r => HexToBytes(r.EntryHashBlake2b)).ToList();
        while (level.Count > 1)
        {
            var next = new List<byte[]>((level.Count + 1) / 2);
            for (int i = 0; i < level.Count; i += 2)
            {
                var left  = level[i];
                var right = (i + 1 < level.Count) ? level[i + 1] : level[i];
                var buf = new byte[left.Length + right.Length];
                Buffer.BlockCopy(left,  0, buf, 0,           left.Length);
                Buffer.BlockCopy(right, 0, buf, left.Length, right.Length);
                next.Add(Blake2bHash.Hash(buf, 32).Digest);
            }
            level = next;
        }
        return Convert.ToHexString(level[0]);
    }

    private static byte[] HexToBytes(string hex)
    {
        var b = new byte[hex.Length / 2];
        for (int i = 0; i < b.Length; i++)
            b[i] = byte.Parse(hex.AsSpan(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return b;
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
