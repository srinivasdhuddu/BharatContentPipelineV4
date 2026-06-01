// Bharat Cinema OS · TASK_BHARAT_SCORE_ENGINE — per-NativityLane
// raga catalogue + microtone tuning (closed-form, signed).
//
// Honest scope (Charter Rule 12): this primitive owns the LOCKED,
// SIGNED catalogue of one signature raga per NativityLane (17 of
// 17), with cents-offset microtone arrays and mood tags. It does
// NOT generate audio. ACPBR 10.2 already ships physics-driven audio
// directives; the catalogue here is what TASK_BHARAT_SCORE_ENGINE
// names as "per-NativityLane raga catalogue + microtone tuning".
// Pipeline consumers (Bse instrument bank, ACPBR audio composer)
// can LookupRaga(lane) → signed RagaEntry and synthesise from the
// returned cents-offset array.
//
// Ns: cinema.bse.raga.catalogue
// Pure-static, deterministic, RSA-signed.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bse.V1.Raga;

public enum RagaMoodFamily
{
    Bhakti = 1,
    Karuna = 2,
    Veera = 3,
    Shringara = 4,
    Adbhuta = 5,
    Shanta = 6,
}

public sealed record RagaEntry(
    string Schema,
    string LaneTag,
    int LaneOrdinal,
    string RagaName,
    int RootMidi,                                  // 0..127
    ImmutableArray<int> ScaleCents,                // ascending, last < 1200, count in [5,12]
    string MoodFamilyTag,                          // lowercase enum tag
    int MoodFamilyOrdinal,
    string EntryHashBlake2b)
{
    public const string SchemaTag = "cinema.bse.raga.entry.v1";
    public const int ScaleToneMin = 5;
    public const int ScaleToneMax = 12;
    public const int RootMidiMin = 0;
    public const int RootMidiMax = 127;
    public const int OctaveCents = 1200;
}

public sealed record RagaCatalogue(
    string Schema,
    int EntryCount,
    string EntriesMerkleBlake2b,
    string CatalogueHashBlake2b,
    string SignatureHex,
    ImmutableArray<RagaEntry> Entries)
{
    public const string SchemaTag = "cinema.bse.raga.catalogue.v1";
    public const int ExpectedEntryCount = 17;
}

public static class RagaCatalogueSigner
{
    public const string Ns = "cinema.bse.raga.catalogue";

    // Locked signature raga per NativityLane. Cents arrays are 12-TET
    // approximations of the scale degrees (S R G M P D N within an
    // octave). The microtone footnote is the cents offset; a Carnatic
    // / Hindustani performance applies sruti-level cents shifts to
    // these scale degrees, which downstream synths consume.
    private static readonly (NativityLane Lane, string Name, int[] Cents, RagaMoodFamily Mood)[] Locked =
    [
        (NativityLane.N01Telugu,    "Mohanam",     new[]{0,200,400,700,900},           RagaMoodFamily.Bhakti),     // pentatonic, devotional
        (NativityLane.N02Hindi,     "Yaman",       new[]{0,200,400,600,700,900,1100},  RagaMoodFamily.Shringara),  // evening, romance
        (NativityLane.N03Tamil,     "Kalyani",     new[]{0,200,400,600,700,900,1100},  RagaMoodFamily.Bhakti),     // Carnatic mela 65
        (NativityLane.N04Kannada,   "Bhairavi",    new[]{0,100,300,500,700,800,1000},  RagaMoodFamily.Karuna),     // devotional plaintive
        (NativityLane.N05Malayalam, "Hindolam",    new[]{0,300,500,700,1000},          RagaMoodFamily.Karuna),     // melancholy
        (NativityLane.N06Marathi,   "Bhimpalasi",  new[]{0,300,500,700,900,1000},      RagaMoodFamily.Shringara),  // afternoon devotion+love
        (NativityLane.N07Bengali,   "Megh",        new[]{0,200,500,700,1000},          RagaMoodFamily.Karuna),     // monsoon, Tagore
        (NativityLane.N08Gujarati,  "Sohini",      new[]{0,100,400,600,800,1100},      RagaMoodFamily.Shringara),  // late-night romance
        (NativityLane.N09Punjabi,   "Pahadi",      new[]{0,200,400,700,900},           RagaMoodFamily.Adbhuta),    // folk, wonder
        (NativityLane.N10Odia,      "Bilahari",    new[]{0,200,400,700,900,1100},      RagaMoodFamily.Bhakti),     // morning devotion
        (NativityLane.N11Assamese,  "Khamaj",      new[]{0,200,400,500,700,900,1000},  RagaMoodFamily.Shringara),  // Borgeet base
        (NativityLane.N12EnglishIN, "Bilaval",     new[]{0,200,400,500,700,900,1100},  RagaMoodFamily.Shanta),     // major-scale-equivalent, secular
        (NativityLane.N13Sanskrit,  "Saraswati",   new[]{0,200,600,700,900},           RagaMoodFamily.Bhakti),     // mantra-aligned
        (NativityLane.N14Urdu,      "Darbari",     new[]{0,200,300,500,700,800,1000},  RagaMoodFamily.Karuna),     // ghazal-aligned solemnity
        (NativityLane.N15Bhojpuri,  "Tilak Kamod", new[]{0,200,400,500,700,900,1100},  RagaMoodFamily.Adbhuta),    // folk, festive wonder
        (NativityLane.N16Sinhala,   "Sindhi Bhairavi", new[]{0,100,300,500,700,800,1000,1100}, RagaMoodFamily.Karuna), // lament
        (NativityLane.N17Nepali,    "Pahari",      new[]{0,200,400,700,900,1100},      RagaMoodFamily.Adbhuta),    // mountain, wonder
    ];

    public static RagaCatalogue MintLocked(BigInteger d, BigInteger eExp, BigInteger n)
    {
        var entries = Locked
            .OrderBy(t => (int)t.Lane)
            .Select(t => MintEntry(t.Lane, t.Name, t.Cents, t.Mood))
            .ToImmutableArray();
        if (entries.Length != RagaCatalogue.ExpectedEntryCount)
            throw new InvalidOperationException(Reason("entry-count-not-17"));

        // strictly ascending lane ordinals
        for (int i = 1; i < entries.Length; i++)
        {
            if (entries[i].LaneOrdinal <= entries[i - 1].LaneOrdinal)
                throw new InvalidOperationException(Reason("lane-ordinal-not-strict-ascending"));
        }

        var merkle = ComputeEntriesMerkle(entries);
        var draft = new RagaCatalogue(
            Schema: RagaCatalogue.SchemaTag,
            EntryCount: entries.Length,
            EntriesMerkleBlake2b: merkle,
            CatalogueHashBlake2b: "",
            SignatureHex: "",
            Entries: entries);
        return Sign(draft, d, n);
    }

    public static bool Verify(RagaCatalogue r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != RagaCatalogue.SchemaTag) return false;
        if (r.EntryCount != RagaCatalogue.ExpectedEntryCount) return false;
        if (r.Entries.IsDefault || r.Entries.Length != r.EntryCount) return false;
        if (string.IsNullOrEmpty(r.EntriesMerkleBlake2b)) return false;
        if (string.IsNullOrEmpty(r.CatalogueHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;

        // Structural re-validation of each entry + merkle re-compute
        for (int i = 0; i < r.Entries.Length; i++)
        {
            var e = r.Entries[i];
            if (!IsEntryWellFormed(e)) return false;
            if (i > 0 && e.LaneOrdinal <= r.Entries[i - 1].LaneOrdinal) return false;

            var derived = MintEntry(
                (NativityLane)e.LaneOrdinal, e.RagaName,
                e.ScaleCents.ToArray(),
                (RagaMoodFamily)e.MoodFamilyOrdinal);
            if (derived.EntryHashBlake2b != e.EntryHashBlake2b) return false;
        }
        var merkle = ComputeEntriesMerkle(r.Entries);
        if (!string.Equals(merkle, r.EntriesMerkleBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var bytes = CatalogueCanonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.CatalogueHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static RagaEntry LookupRaga(RagaCatalogue cat, NativityLane lane)
    {
        ArgumentNullException.ThrowIfNull(cat);
        int ord = (int)lane;
        for (int i = 0; i < cat.Entries.Length; i++)
        {
            if (cat.Entries[i].LaneOrdinal == ord) return cat.Entries[i];
        }
        throw new InvalidOperationException(Reason($"lane-not-found:{lane.Tag()}"));
    }

    private static RagaEntry MintEntry(NativityLane lane, string name, int[] cents, RagaMoodFamily mood)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException(Reason("raga-name-empty"));
        if (cents is null || cents.Length < RagaEntry.ScaleToneMin || cents.Length > RagaEntry.ScaleToneMax)
            throw new InvalidOperationException(Reason("scale-tone-count-out-of-range"));
        // ascending and within octave; root must be 0
        if (cents[0] != 0)
            throw new InvalidOperationException(Reason("scale-cents-must-start-at-0"));
        for (int i = 1; i < cents.Length; i++)
        {
            if (cents[i] <= cents[i - 1])
                throw new InvalidOperationException(Reason("scale-cents-not-strictly-ascending"));
            if (cents[i] >= RagaEntry.OctaveCents)
                throw new InvalidOperationException(Reason("scale-cents-exceeds-octave"));
        }
        if (!Enum.IsDefined(typeof(NativityLane), lane))
            throw new InvalidOperationException(Reason("lane-undefined"));
        if (!Enum.IsDefined(typeof(RagaMoodFamily), mood))
            throw new InvalidOperationException(Reason("mood-undefined"));

        var laneOrd = (int)lane;
        var laneTag = lane.Tag();
        var scale = cents.ToImmutableArray();
        var entryHash = ComputeEntryHash(laneOrd, laneTag, name, RootMidiDefault, scale, mood);

        return new RagaEntry(
            Schema: RagaEntry.SchemaTag,
            LaneTag: laneTag,
            LaneOrdinal: laneOrd,
            RagaName: name,
            RootMidi: RootMidiDefault,
            ScaleCents: scale,
            MoodFamilyTag: mood.ToString().ToLowerInvariant(),
            MoodFamilyOrdinal: (int)mood,
            EntryHashBlake2b: entryHash);
    }

    private const int RootMidiDefault = 60; // middle C — caller may key-shift downstream

    private static bool IsEntryWellFormed(RagaEntry e)
    {
        if (e is null) return false;
        if (e.Schema != RagaEntry.SchemaTag) return false;
        if (string.IsNullOrEmpty(e.LaneTag) || string.IsNullOrEmpty(e.RagaName)) return false;
        if (e.LaneOrdinal < 1 || e.LaneOrdinal > NativityLaneExtensions.ExpectedCount) return false;
        if (e.RootMidi < RagaEntry.RootMidiMin || e.RootMidi > RagaEntry.RootMidiMax) return false;
        if (e.ScaleCents.IsDefault) return false;
        if (e.ScaleCents.Length < RagaEntry.ScaleToneMin || e.ScaleCents.Length > RagaEntry.ScaleToneMax) return false;
        if (e.ScaleCents[0] != 0) return false;
        for (int i = 1; i < e.ScaleCents.Length; i++)
        {
            if (e.ScaleCents[i] <= e.ScaleCents[i - 1]) return false;
            if (e.ScaleCents[i] >= RagaEntry.OctaveCents) return false;
        }
        if (string.IsNullOrEmpty(e.EntryHashBlake2b) || e.EntryHashBlake2b.Length != 64) return false;
        if (!Enum.IsDefined(typeof(RagaMoodFamily), e.MoodFamilyOrdinal)) return false;
        if (e.MoodFamilyTag != ((RagaMoodFamily)e.MoodFamilyOrdinal).ToString().ToLowerInvariant()) return false;
        return true;
    }

    private static string ComputeEntryHash(int laneOrd, string laneTag, string name, int rootMidi, ImmutableArray<int> cents, RagaMoodFamily mood)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteNumber("laneOrd", laneOrd);
            w.WriteString("laneTag", laneTag);
            w.WriteString("name", name);
            w.WriteNumber("root", rootMidi);
            w.WriteStartArray("cents");
            foreach (var c in cents) w.WriteNumberValue(c);
            w.WriteEndArray();
            w.WriteNumber("moodOrd", (int)mood);
            w.WriteEndObject();
        }
        var h = Blake2bHash.Hash(ms.ToArray(), 32);
        return Convert.ToHexString(h.Digest);
    }

    private static string ComputeEntriesMerkle(ImmutableArray<RagaEntry> entries)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartArray();
            foreach (var e in entries) w.WriteStringValue(e.EntryHashBlake2b);
            w.WriteEndArray();
        }
        var h = Blake2bHash.Hash(ms.ToArray(), 32);
        return Convert.ToHexString(h.Digest);
    }

    private static RagaCatalogue Sign(RagaCatalogue r, BigInteger d, BigInteger n)
    {
        var bytes = CatalogueCanonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            CatalogueHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] CatalogueCanonical(RagaCatalogue r)
    {
        var stripped = r with { CatalogueHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteNumber("entryCount", stripped.EntryCount);
            w.WriteString("merkle", stripped.EntriesMerkleBlake2b);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
