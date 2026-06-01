// Bharat Master P0i — Pillar CPF · EmergentBeatProposer pure-static.
//
// Reads a resolved ScenePressureField and emits brother's promised
// "emergent beat" — a signed proposal for what the next beat should
// be, derived from the pressure field rather than from a screenplay
// graph. The proposal is advisory; downstream orchestration (and
// the P0k Reflective Pass) may override.
//
// Pure-static + stateless (Lock-Practice Charter rule #7).
// Ns = "cinema.cpf.beat" echoed in every reason (charter #5).
// Determinism contract: same input → byte-equal canonical JSON →
// identical Blake2b → identical RSA signature.
//
// HONEST SCOPE (charter rule #12): the kind→threshold table is
// deliberately a defensible 4-bucket mapping. Multi-beat composition
// (e.g. confrontation → silence → resolve sequences across ticks)
// is deferred to P0k. Cross-language nuance is deferred to the
// later Asset Library epic.

using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace CinemaOS.Cpf;

/// <summary>
/// Pillar CPF · pure-static emergent-beat proposer.
/// </summary>
public static class EmergentBeatProposer
{
    private const string Ns = "cinema.cpf.beat";

    /// <summary>Imbalance ≥ this ⇒ kind="confrontation".</summary>
    public const double ConfrontationThreshold = 0.6;

    /// <summary>Imbalance ∈ [Tension, Confrontation) ⇒ kind="tension".</summary>
    public const double TensionThreshold = 0.3;

    /// <summary>Imbalance ∈ [Drift, Tension) ⇒ kind="drift". Below ⇒ "stillness".</summary>
    public const double DriftThreshold = 0.1;

    /// <summary>
    /// Pair-pressure delta (max − min on dominant axis) below this
    /// suppresses the counter-character — the scene has a clear
    /// focus but no clear opponent yet.
    /// </summary>
    public const double CounterMinDelta = 0.1;

    /// <summary>
    /// Produce an <see cref="EmergentBeatProposal"/> from a resolved
    /// <see cref="ScenePressureField"/>.
    /// </summary>
    public static EmergentBeatProposal Propose(ScenePressureField field)
    {
        var axis = field.DominantAxis;
        var kind = ClassifyKind(field.Imbalance);

        // Empty scene → stillness, no focus.
        if (field.Characters.Length == 0)
        {
            return new EmergentBeatProposal(
                TimestampUtc: field.TimestampUtc,
                BeatKind: "stillness",
                FocusCharacterId: string.Empty,
                CounterCharacterId: null,
                DominantAxis: axis,
                Intensity: 0.0,
                Confidence: 0.0,
                Reason: $"{Ns}.propose.empty.axis={axis}");
        }

        // Focus = argmax pressure on dominant axis.
        //   Tie-break: lowest CharacterId by ordinal.
        var axisIdx = (int)axis;
        var focusIdx = 0;
        var focusVal = field.Characters[0].Pressures[axisIdx];
        for (var i = 1; i < field.Characters.Length; i++)
        {
            var v = field.Characters[i].Pressures[axisIdx];
            if (v > focusVal ||
                (v == focusVal && string.CompareOrdinal(
                    field.Characters[i].CharacterId,
                    field.Characters[focusIdx].CharacterId) < 0))
            {
                focusVal = v;
                focusIdx = i;
            }
        }
        var focus = field.Characters[focusIdx].CharacterId;

        // Counter = argmin on dominant axis when the delta is large
        // enough; else null.
        string? counter = null;
        var counterIdx = 0;
        var counterVal = field.Characters[0].Pressures[axisIdx];
        for (var i = 1; i < field.Characters.Length; i++)
        {
            var v = field.Characters[i].Pressures[axisIdx];
            if (v < counterVal ||
                (v == counterVal && string.CompareOrdinal(
                    field.Characters[i].CharacterId,
                    field.Characters[counterIdx].CharacterId) < 0))
            {
                counterVal = v;
                counterIdx = i;
            }
        }
        if (counterIdx != focusIdx &&
            (focusVal - counterVal) >= CounterMinDelta)
        {
            counter = field.Characters[counterIdx].CharacterId;
        }

        // Confidence = top1 - top2 on dominant axis, clamped [0,1].
        var confidence = TopGap(field, axisIdx);

        // Intensity = Imbalance × (0.5 + 0.5·Polarisation), clamped.
        var intensity = Clamp01(
            field.Imbalance * (0.5 + 0.5 * field.Polarisation));

        return new EmergentBeatProposal(
            TimestampUtc: field.TimestampUtc,
            BeatKind: kind,
            FocusCharacterId: focus,
            CounterCharacterId: counter,
            DominantAxis: axis,
            Intensity: intensity,
            Confidence: confidence,
            Reason:
                $"{Ns}.propose.kind={kind}.focus={focus}." +
                $"counter={counter ?? "-"}.axis={axis}." +
                $"imb={field.Imbalance:F4}.pol={field.Polarisation:F4}." +
                $"int={intensity:F4}.cfd={confidence:F4}");
    }

    /// <summary>Canonical JSON of one emergent beat proposal.</summary>
    public static byte[] CanonicalJson(EmergentBeatProposal proposal)
    {
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling =
                System.Text.Json.Serialization.JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions
        {
            Indented = false, SkipValidation = false,
        }))
        {
            JsonSerializer.Serialize(w, proposal, opts);
        }
        return ms.ToArray();
    }

    /// <summary>Blake2b-256 hex of the proposal's canonical JSON.</summary>
    public static string Blake2bHex(EmergentBeatProposal proposal)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(proposal), 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>Textbook-RSA sign — fixture triple round-trips.</summary>
    public static string SignHex(
        EmergentBeatProposal proposal, BigInteger d, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(proposal), 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return sig.ToString("X", CultureInfo.InvariantCulture);
    }

    /// <summary>Verify a previously generated signature.</summary>
    public static bool VerifyHex(
        EmergentBeatProposal proposal, string signatureHex,
        BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(signatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(proposal), 32);
        var expected = new BigInteger(
            hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse(
            "0" + signatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expected;
    }

    private static string ClassifyKind(double imbalance)
    {
        if (imbalance >= ConfrontationThreshold) return "confrontation";
        if (imbalance >= TensionThreshold) return "tension";
        if (imbalance >= DriftThreshold) return "drift";
        return "stillness";
    }

    private static double TopGap(ScenePressureField field, int axisIdx)
    {
        if (field.Characters.Length < 2) return 0.0;
        var top1 = double.NegativeInfinity;
        var top2 = double.NegativeInfinity;
        for (var i = 0; i < field.Characters.Length; i++)
        {
            var v = field.Characters[i].Pressures[axisIdx];
            if (v > top1) { top2 = top1; top1 = v; }
            else if (v > top2) { top2 = v; }
        }
        return Clamp01(top1 - top2);
    }

    private static double Clamp01(double v) =>
        v < 0 ? 0 : (v > 1 ? 1 : v);
}
