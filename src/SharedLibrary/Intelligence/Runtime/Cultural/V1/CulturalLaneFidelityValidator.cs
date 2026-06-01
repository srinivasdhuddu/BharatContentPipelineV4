// Bharat Cinema OS · Stream 12 — Cultural-Lane Fidelity Validator.
// Per AIM §11 Stream 12: "Cultural-lane fidelity validation across all
// 17 lanes" — given a signed CulturalLaneFidelityRubric + a signed
// EnsEmotionalTensor + a NativityLane + a beat-type hint, produce a
// signed verdict in {ok|warn|veto}.
//
// Verdict closed-form rules:
//   - bhakti beat:   divinity < MinDivinityForBhakti   → veto
//                    divinity < MinDivinityForBhakti+0.10 → warn
//                    else                                  → ok
//   - romance beat:  intimacy < MinIntimacyForRomance  → veto
//                    intimacy < MinIntimacyForRomance+0.10 → warn
//                    else                                  → ok
//   - melancholy:    grief > MaxGriefCeiling           → veto
//                    grief > MaxGriefCeiling - 0.05    → warn
//                    else                              → ok
//   - other beats are always "ok" (rubric does not constrain them).
//
// Ns: runtime.cultural.lane.validator
// Pure-static, deterministic, RSA-signed; verdict + breach magnitude
// re-derived in Verify so forgery breaks.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Cultural.V1;

public enum CulturalBeatKind
{
    Bhakti = 1,
    Romance = 2,
    Melancholy = 3,
    Other = 4,
}

public static class CulturalBeatKindExtensions
{
    public static string Tag(this CulturalBeatKind k) => k switch
    {
        CulturalBeatKind.Bhakti     => "bhakti",
        CulturalBeatKind.Romance    => "romance",
        CulturalBeatKind.Melancholy => "melancholy",
        CulturalBeatKind.Other      => "other",
        _ => throw new InvalidOperationException("unknown-beat-kind:" + k),
    };
}

public sealed record CulturalLaneFidelityVerdict(
    string Schema,
    string BeatId,
    string LaneTag,
    string BeatKindTag,
    string Verdict,                 // ok | warn | veto
    double BreachMagnitude,         // ≥ 0; 0 when ok
    string SourceTensorHashBlake2b,
    string RubricHashBlake2b,
    string VerdictHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "runtime.cultural.lane.verdict.v1";
    public static readonly ImmutableArray<string> ValidVerdicts =
        ImmutableArray.Create("ok", "warn", "veto");
}

public static class CulturalLaneFidelityValidator
{
    public const string Ns = "runtime.cultural.lane.validator";
    public const double WarnBand = 0.10;
    public const double MelancholyWarnBand = 0.05;

    public static CulturalLaneFidelityVerdict Validate(
        CulturalLaneFidelityRubric rubric,
        EnsEmotionalTensor tensor,
        NativityLane lane,
        CulturalBeatKind beatKind,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(rubric);
        ArgumentNullException.ThrowIfNull(tensor);
        if (!CulturalLaneFidelityRubricSigner.Verify(rubric, eExp, n))
            throw new InvalidOperationException(Reason("rubric-unverified"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b) || string.IsNullOrEmpty(tensor.SignatureHex))
            throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrWhiteSpace(tensor.BeatId))
            throw new InvalidOperationException(Reason("beat-id-empty"));

        string laneTag = lane.Tag();
        var entry = rubric.Entries.FirstOrDefault(e => e.LaneTag == laneTag)
            ?? throw new InvalidOperationException(Reason("lane-missing-from-rubric:" + laneTag));

        var (verdict, breach) = Score(tensor, entry, beatKind);

        var draft = new CulturalLaneFidelityVerdict(
            Schema: CulturalLaneFidelityVerdict.SchemaTag,
            BeatId: tensor.BeatId,
            LaneTag: laneTag,
            BeatKindTag: beatKind.Tag(),
            Verdict: verdict,
            BreachMagnitude: breach,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            RubricHashBlake2b: rubric.RubricHashBlake2b,
            VerdictHashBlake2b: "",
            SignatureHex: "");
        return Sign(draft, d, n);
    }

    public static bool Verify(CulturalLaneFidelityVerdict v, BigInteger eExp, BigInteger n)
    {
        if (v is null) return false;
        if (v.Schema != CulturalLaneFidelityVerdict.SchemaTag) return false;
        if (!CulturalLaneFidelityVerdict.ValidVerdicts.Contains(v.Verdict)) return false;
        if (!(v.BreachMagnitude >= 0.0 && double.IsFinite(v.BreachMagnitude))) return false;
        if (string.IsNullOrEmpty(v.VerdictHashBlake2b) || string.IsNullOrEmpty(v.SignatureHex)) return false;
        if (!NativityLaneExtensions.TryParse(v.LaneTag, out _)) return false;

        var bytes = Canonical(v);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), v.VerdictHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + v.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static (string verdict, double breach) Score(
        EnsEmotionalTensor tensor, CulturalLaneEntry entry, CulturalBeatKind beatKind)
    {
        return beatKind switch
        {
            CulturalBeatKind.Bhakti => ScoreFloor(tensor.Divinity, entry.MinDivinityForBhaktiBeat, WarnBand),
            CulturalBeatKind.Romance => ScoreFloor(tensor.Intimacy, entry.MinIntimacyForRomanceBeat, WarnBand),
            CulturalBeatKind.Melancholy => ScoreCeiling(tensor.Grief, entry.MaxGriefCeiling, MelancholyWarnBand),
            CulturalBeatKind.Other => ("ok", 0.0),
            _ => ("ok", 0.0),
        };
    }

    private static (string verdict, double breach) ScoreFloor(double actual, double floor, double warnBand)
    {
        if (actual < floor)               return ("veto", floor - actual);
        if (actual < floor + warnBand)    return ("warn", (floor + warnBand) - actual);
        return ("ok", 0.0);
    }

    private static (string verdict, double breach) ScoreCeiling(double actual, double ceiling, double warnBand)
    {
        if (actual > ceiling)              return ("veto", actual - ceiling);
        if (actual > ceiling - warnBand)   return ("warn", actual - (ceiling - warnBand));
        return ("ok", 0.0);
    }

    private static CulturalLaneFidelityVerdict Sign(CulturalLaneFidelityVerdict v, BigInteger d, BigInteger n)
    {
        var bytes = Canonical(v);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return v with
        {
            VerdictHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] Canonical(CulturalLaneFidelityVerdict v)
    {
        var stripped = v with { VerdictHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteString("beatId", stripped.BeatId);
            w.WriteString("lane", stripped.LaneTag);
            w.WriteString("beatKind", stripped.BeatKindTag);
            w.WriteString("verdict", stripped.Verdict);
            w.WriteString("breach", stripped.BreachMagnitude.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("tensorHash", stripped.SourceTensorHashBlake2b);
            w.WriteString("rubricHash", stripped.RubricHashBlake2b);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
