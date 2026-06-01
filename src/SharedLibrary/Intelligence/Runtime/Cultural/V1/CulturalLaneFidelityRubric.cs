// Bharat Cinema OS · Stream 12 — Cultural-lane fidelity rubric (17 lanes).
// Per AIM §11 Stream 12: "Cultural-lane fidelity validation across all 17
// lanes" + must include a Telugu-lane-specific rubric.
//
// Sealed table of 17 entries (one per NativityLane) carrying:
//   - LanguageFamily anchor    (Dravidian / Indo-Aryan / Sanskritic)
//   - RegionalEthosTag         (3-letter mnemonic)
//   - MinDivinityForBhaktiBeat (lane-specific floor when scene is devotional)
//   - MinIntimacyForRomanceBeat
//   - MaxGriefCeiling           (lane tolerance for melancholy)
//   - HallmarkPhrase            (one verbatim cultural anchor)
//
// Pure-static, deterministic, RSA-signed table. Telugu (N01) carries
// devotional-floor 0.55 explicitly per spec rider.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Cultural.V1;

public sealed record CulturalLaneEntry(
    string Schema,
    string LaneTag,
    string LanguageFamily,
    string RegionalEthosTag,
    double MinDivinityForBhaktiBeat,
    double MinIntimacyForRomanceBeat,
    double MaxGriefCeiling,
    string HallmarkPhrase,
    string EntryHashBlake2b)
{
    public const string SchemaTag = "runtime.cultural.lane.entry.v1";
}

public sealed record CulturalLaneFidelityRubric(
    string Schema,
    ImmutableArray<CulturalLaneEntry> Entries,
    string EntriesMerkleHashBlake2b,
    string RubricHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "runtime.cultural.lane.rubric.v1";
    public const int ExpectedEntryCount = 17;
}

public static class CulturalLaneFidelityRubricSigner
{
    public const string Ns = "runtime.cultural.lane.fidelity";

    public static CulturalLaneFidelityRubric MintCanonical(BigInteger d, BigInteger n)
    {
        var entries = ImmutableArray.CreateBuilder<CulturalLaneEntry>(NativityLaneExtensions.ExpectedCount);
        foreach (var lane in Enum.GetValues<NativityLane>())
        {
            var (family, ethos, hallmark) = LaneProfile(lane);
            // Lane-specific floors:
            //  Telugu N01: devotional-floor 0.55 explicit per spec rider.
            //  Sanskrit N13: highest devotional floor 0.60.
            //  EnglishIN N12: lowest devotional floor 0.30 (secular tilt).
            //  Default: 0.45.
            double minDivBhakti = lane switch
            {
                NativityLane.N01Telugu    => 0.55,
                NativityLane.N13Sanskrit  => 0.60,
                NativityLane.N12EnglishIN => 0.30,
                _ => 0.45,
            };
            double minIntimacyRomance = lane switch
            {
                NativityLane.N12EnglishIN => 0.40,
                NativityLane.N13Sanskrit  => 0.35,
                _ => 0.50,
            };
            double maxGrief = lane switch
            {
                // Bengali / Malayalam celebrated for melancholy → higher ceiling
                NativityLane.N05Malayalam => 0.95,
                NativityLane.N07Bengali   => 0.95,
                _ => 0.85,
            };
            var entry = HashEntry(new CulturalLaneEntry(
                Schema: CulturalLaneEntry.SchemaTag,
                LaneTag: lane.Tag(),
                LanguageFamily: family,
                RegionalEthosTag: ethos,
                MinDivinityForBhaktiBeat: minDivBhakti,
                MinIntimacyForRomanceBeat: minIntimacyRomance,
                MaxGriefCeiling: maxGrief,
                HallmarkPhrase: hallmark,
                EntryHashBlake2b: ""));
            entries.Add(entry);
        }
        var arr = entries.ToImmutable();
        if (arr.Length != CulturalLaneFidelityRubric.ExpectedEntryCount)
            throw new InvalidOperationException(Reason("entry-count-mismatch"));
        // Strict ordinal-ascending validation for canonical ordering:
        for (int i = 1; i < arr.Length; i++)
            if (string.CompareOrdinal(arr[i - 1].LaneTag, arr[i].LaneTag) >= 0)
                throw new InvalidOperationException(Reason("lane-tags-not-strictly-ascending"));

        var merkle = MerkleHash(arr);
        var draft = new CulturalLaneFidelityRubric(
            Schema: CulturalLaneFidelityRubric.SchemaTag,
            Entries: arr,
            EntriesMerkleHashBlake2b: merkle,
            RubricHashBlake2b: "",
            SignatureHex: "");
        return Sign(draft, d, n);
    }

    public static bool Verify(CulturalLaneFidelityRubric r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != CulturalLaneFidelityRubric.SchemaTag) return false;
        if (r.Entries.IsDefault || r.Entries.Length != CulturalLaneFidelityRubric.ExpectedEntryCount) return false;
        for (int i = 0; i < r.Entries.Length; i++)
        {
            var e = r.Entries[i];
            if (e.Schema != CulturalLaneEntry.SchemaTag) return false;
            if (!NativityLaneExtensions.TryParse(e.LaneTag, out _)) return false;
            if (!InUnit(e.MinDivinityForBhaktiBeat)) return false;
            if (!InUnit(e.MinIntimacyForRomanceBeat)) return false;
            if (!InUnit(e.MaxGriefCeiling)) return false;
            if (string.IsNullOrWhiteSpace(e.HallmarkPhrase)) return false;
            if (i > 0 && string.CompareOrdinal(r.Entries[i - 1].LaneTag, e.LaneTag) >= 0) return false;
            var rehashed = HashEntry(e with { EntryHashBlake2b = "" });
            if (!string.Equals(rehashed.EntryHashBlake2b, e.EntryHashBlake2b, StringComparison.OrdinalIgnoreCase))
                return false;
        }
        if (!string.Equals(MerkleHash(r.Entries), r.EntriesMerkleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.RubricHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static (string family, string ethos, string hallmark) LaneProfile(NativityLane lane) => lane switch
    {
        NativityLane.N01Telugu    => ("Dravidian",  "BHK", "Telugu Bhakti — Annamayya tradition"),
        NativityLane.N02Hindi     => ("Indo-Aryan", "RAS", "Hindi Rasa — Bharata Natya Shastra"),
        NativityLane.N03Tamil     => ("Dravidian",  "SAN", "Tamil Sangam — Akam and Puram"),
        NativityLane.N04Kannada   => ("Dravidian",  "VAC", "Kannada Vachana — Basavanna"),
        NativityLane.N05Malayalam => ("Dravidian",  "MEL", "Malayalam Marubhumi — melancholy lyricism"),
        NativityLane.N06Marathi   => ("Indo-Aryan", "VAR", "Marathi Varkari — Tukaram abhang"),
        NativityLane.N07Bengali   => ("Indo-Aryan", "TAG", "Bengali Tagore — Rabindrasangit"),
        NativityLane.N08Gujarati  => ("Indo-Aryan", "GAR", "Gujarati Garba — Navratri pulse"),
        NativityLane.N09Punjabi   => ("Indo-Aryan", "GUR", "Punjabi Gurbani — Sikh devotion"),
        NativityLane.N10Odia      => ("Indo-Aryan", "JAG", "Odia Jagannath — Pattachitra"),
        NativityLane.N11Assamese  => ("Indo-Aryan", "BIH", "Assamese Bihu — riverine cycle"),
        NativityLane.N12EnglishIN => ("Indo-Aryan", "URB", "EnglishIN Urban-secular cosmopolitan"),
        NativityLane.N13Sanskrit  => ("Sanskritic", "VED", "Sanskrit Vedic — shloka cadence"),
        NativityLane.N14Urdu      => ("Indo-Aryan", "GHZ", "Urdu Ghazal — Ghalib tehzeeb"),
        NativityLane.N15Bhojpuri  => ("Indo-Aryan", "FOL", "Bhojpuri Folk — Sohar Birha"),
        NativityLane.N16Sinhala   => ("Indo-Aryan", "JAT", "Sinhala Jataka — Sri Lankan canon"),
        NativityLane.N17Nepali    => ("Indo-Aryan", "HIM", "Nepali Himalayan — Lokageet"),
        _ => throw new InvalidOperationException(Reason("unknown-lane:" + lane)),
    };

    private static CulturalLaneEntry HashEntry(CulturalLaneEntry e)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", e.Schema);
            w.WriteString("lane", e.LaneTag);
            w.WriteString("family", e.LanguageFamily);
            w.WriteString("ethos", e.RegionalEthosTag);
            w.WriteString("minDivBhakti", e.MinDivinityForBhaktiBeat.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("minIntRomance", e.MinIntimacyForRomanceBeat.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("maxGrief", e.MaxGriefCeiling.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("hallmark", e.HallmarkPhrase);
            w.WriteEndObject();
        }
        var hash = Blake2bHash.Hash(ms.ToArray(), 32);
        return e with { EntryHashBlake2b = Convert.ToHexString(hash.Digest) };
    }

    private static string MerkleHash(ImmutableArray<CulturalLaneEntry> entries)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartArray();
            foreach (var e in entries) w.WriteStringValue(e.EntryHashBlake2b);
            w.WriteEndArray();
        }
        var hash = Blake2bHash.Hash(ms.ToArray(), 32);
        return Convert.ToHexString(hash.Digest);
    }

    private static CulturalLaneFidelityRubric Sign(CulturalLaneFidelityRubric r, BigInteger d, BigInteger n)
    {
        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            RubricHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] Canonical(CulturalLaneFidelityRubric r)
    {
        var stripped = r with { RubricHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteString("entriesMerkle", stripped.EntriesMerkleHashBlake2b);
            w.WriteNumber("entryCount", stripped.Entries.Length);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static bool InUnit(double v) => double.IsFinite(v) && v >= 0.0 && v <= 1.0;
    public static string Reason(string detail) => $"{Ns}/{detail}";
}
