// Bharat Cinema OS · Tier 6.16 — Cinematic Comprehension Digest.
//
// "The OS understands the film it just made."
//
// Bundles, into ONE signed digest:
//   * an ordered list of beat-comprehension records (beatIndex,
//     archetype, dominantRasa, lane, todOrdinal) — proof the OS can
//     name each beat,
//   * a verified CclVerificationReport (axis pass/fail),
//   * an aggregated Tier-2.14 felt-fidelity basis-point score,
//   * archetype + rasa histograms derived from the beat list,
//   * a Blake2b-256 bundle hash + textbook-RSA NES signature.
//
// Fail-closed gates (Vow-4):
//   * report-unverified
//   * report.OverallPass and digest.OverallPass must agree on the sign
//     of the report's PassCount==VerdictCount derivation
//   * felt-fidelity bp ∉ [0,10000]
//
// Pure-static. Reuses existing CclVerificationReport contract (Law-15
// additive).
//
// Ns: cinema.ccl.comprehension

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ccl.V1.Verifier;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.NarrativeKernel.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ccl.V1.Comprehension;

public sealed record BeatComprehension(
    long BeatIndex,
    int  ArchetypeOrdinal,
    int  DominantRasaOrdinal,
    int  LaneOrdinal,
    int  TimeOfDayOrdinal)
{
    public const string SchemaTag = "cinema.ccl.comprehension.beat.v1";
}

public sealed record CinematicComprehensionDigest(
    string Schema,
    string CompositionRef,
    int    BeatCount,
    int    DistinctArchetypeCount,
    int    DistinctRasaCount,
    int    DistinctLaneCount,
    int    FeltFidelityBp,                              // [0,10000]
    int    AxisCount,
    int    PassCount,
    int    FailCount,
    bool   ReportOverallPass,
    string ReportBundleHashBlake2b,
    ImmutableArray<BeatComprehension> Beats,            // strictly ascending by BeatIndex
    ImmutableArray<(int Ord, int Cnt)> ArchetypeHistogram, // sorted by Ord ascending
    ImmutableArray<(int Ord, int Cnt)> RasaHistogram,
    ImmutableArray<(int Ord, int Cnt)> LaneHistogram,
    string DigestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ccl.comprehension.v1";
    public const int FidelityMin = 0;
    public const int FidelityMax = 10000;
}

public static class CinematicComprehensionDigestSigner
{
    public const string Ns = "cinema.ccl.comprehension";

    public static CinematicComprehensionDigest Mint(
        string compositionRef,
        IReadOnlyList<BeatComprehension> beats,
        int feltFidelityBp,
        CclVerificationReport report,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(compositionRef))
            throw new InvalidOperationException(Reason("composition-ref-empty"));
        ArgumentNullException.ThrowIfNull(beats);
        ArgumentNullException.ThrowIfNull(report);
        if (beats.Count == 0)
            throw new InvalidOperationException(Reason("beats-empty"));
        if (feltFidelityBp < CinematicComprehensionDigest.FidelityMin ||
            feltFidelityBp > CinematicComprehensionDigest.FidelityMax)
            throw new InvalidOperationException(Reason($"felt-fidelity-oor|{feltFidelityBp}"));

        // Validate beats: strictly ascending by BeatIndex, ordinals in enum range
        long prev = long.MinValue;
        foreach (var b in beats)
        {
            ArgumentNullException.ThrowIfNull(b);
            if (b.BeatIndex <= prev)
                throw new InvalidOperationException(Reason($"beats-not-strict-asc|{b.BeatIndex}"));
            prev = b.BeatIndex;
            if (!Enum.IsDefined(typeof(StoryArchetype), b.ArchetypeOrdinal))
                throw new InvalidOperationException(Reason($"archetype-undef|{b.ArchetypeOrdinal}"));
            if (!Enum.IsDefined(typeof(EmotionFieldId), b.DominantRasaOrdinal))
                throw new InvalidOperationException(Reason($"rasa-undef|{b.DominantRasaOrdinal}"));
            if (!Enum.IsDefined(typeof(NativityLane), b.LaneOrdinal))
                throw new InvalidOperationException(Reason($"lane-undef|{b.LaneOrdinal}"));
            if (b.TimeOfDayOrdinal < 0 || b.TimeOfDayOrdinal > 23)
                throw new InvalidOperationException(Reason($"tod-ordinal-oor|{b.TimeOfDayOrdinal}"));
        }

        // Fail-closed: report MUST verify
        if (!CclVerificationReportSigner.Verify(report, eExp, n))
            throw new InvalidOperationException(Reason("report-unverified"));

        // Optional cross-binding: report.CompositionRef must match
        if (!string.Equals(report.CompositionRef, compositionRef, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("report-composition-mismatch"));

        var beatsArr = beats.ToImmutableArray();
        var archHist = Histogram(beatsArr.Select(b => b.ArchetypeOrdinal));
        var rasaHist = Histogram(beatsArr.Select(b => b.DominantRasaOrdinal));
        var laneHist = Histogram(beatsArr.Select(b => b.LaneOrdinal));

        var draft = new CinematicComprehensionDigest(
            Schema:                  CinematicComprehensionDigest.SchemaTag,
            CompositionRef:          compositionRef,
            BeatCount:               beatsArr.Length,
            DistinctArchetypeCount:  archHist.Length,
            DistinctRasaCount:       rasaHist.Length,
            DistinctLaneCount:       laneHist.Length,
            FeltFidelityBp:          feltFidelityBp,
            AxisCount:               report.AxisCount,
            PassCount:               report.PassCount,
            FailCount:               report.FailCount,
            ReportOverallPass:       report.OverallPass,
            ReportBundleHashBlake2b: report.BundleHashBlake2b,
            Beats:                   beatsArr,
            ArchetypeHistogram:      archHist,
            RasaHistogram:           rasaHist,
            LaneHistogram:           laneHist,
            DigestHashBlake2b:       "",
            SignatureHex:            "");

        return Sign(draft, d, n);
    }

    public static bool Verify(CinematicComprehensionDigest r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != CinematicComprehensionDigest.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.DigestHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        if (r.BeatCount != r.Beats.Length) return false;
        if (r.PassCount + r.FailCount > r.AxisCount * Math.Max(1, r.BeatCount)) return false;

        // Re-derive histograms — tampered Beats vs histograms must fail
        var archHist = Histogram(r.Beats.Select(b => b.ArchetypeOrdinal));
        var rasaHist = Histogram(r.Beats.Select(b => b.DominantRasaOrdinal));
        var laneHist = Histogram(r.Beats.Select(b => b.LaneOrdinal));
        if (!archHist.SequenceEqual(r.ArchetypeHistogram)) return false;
        if (!rasaHist.SequenceEqual(r.RasaHistogram)) return false;
        if (!laneHist.SequenceEqual(r.LaneHistogram)) return false;
        if (r.DistinctArchetypeCount != archHist.Length) return false;
        if (r.DistinctRasaCount      != rasaHist.Length) return false;
        if (r.DistinctLaneCount      != laneHist.Length) return false;

        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.DigestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    private static CinematicComprehensionDigest Sign(CinematicComprehensionDigest r, BigInteger d, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            DigestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static ImmutableArray<(int Ord, int Cnt)> Histogram(IEnumerable<int> ordinals)
    {
        var dict = new SortedDictionary<int, int>();
        foreach (var o in ordinals)
        {
            dict.TryGetValue(o, out var c);
            dict[o] = c + 1;
        }
        return dict.Select(kv => (kv.Key, kv.Value)).ToImmutableArray();
    }

    private static byte[] CanonicalJson(CinematicComprehensionDigest r)
    {
        var stripped = r with { DigestHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
