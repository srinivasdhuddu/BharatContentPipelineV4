using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Cognitive;

/// <summary>
/// COGNITIVE-LOCK Phase 9 — Intent Bus.
///
/// IntentVector is the only way creators can shape the pipeline beyond
/// the master seed. It is a *named axis*: validated enums, no free-form
/// strings, no raw entropy. The bus mixes intent into seeding via a
/// stable Blake2b derivation so two runs of the same job with the same
/// (baseSeed, intent) produce byte-equal downstream artefacts, and a
/// different intent on the same baseSeed produces a different — but
/// still deterministic and quality-gate-respecting — output.
/// </summary>
public sealed record IntentVector(string Pace, string Tone, string Audience)
{
    private const string Ns = "VL.cog.cil.intent";

    public static readonly string[] Paces     = new[] { "slow", "balanced", "fast" };
    public static readonly string[] Tones     = new[] { "warm", "neutral", "urgent" };
    public static readonly string[] Audiences = new[] { "family", "learner", "fan" };

    public static IntentVector Default { get; } = new("balanced", "neutral", "family");

    public IntentVector Validated()
    {
        if (Array.IndexOf(Paces,     Pace)     < 0) throw new ArgumentException($"{Ns} pace invalid: {Pace}");
        if (Array.IndexOf(Tones,     Tone)     < 0) throw new ArgumentException($"{Ns} tone invalid: {Tone}");
        if (Array.IndexOf(Audiences, Audience) < 0) throw new ArgumentException($"{Ns} audience invalid: {Audience}");
        return this;
    }

    /// <summary>Stable canonical-JSON form used for hashing and signing.</summary>
    public string CanonicalJson()
    {
        var ordered = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["audience"] = Audience,
            ["pace"]     = Pace,
            ["tone"]     = Tone,
        };
        return JsonSerializer.Serialize(ordered);
    }
}

/// <summary>
/// Intent-aware seed derivation. Pure function of (baseSeed, intent).
/// </summary>
public static class IntentSeedDerivation
{
    private const string Ns = "VL.cog.cil.intent.seed";

    public sealed record DerivedSeed(long Value, string IntentDigest, string Reason);

    public static DerivedSeed WithIntent(long baseSeed, IntentVector intent)
    {
        intent.Validated();
        var canonical = intent.CanonicalJson();
        // intent digest first so it can be carried in reason chain.
        var intentDigest = Blake2bHash.Hash(Encoding.UTF8.GetBytes(canonical), 16).Digest;
        // mix base seed + canonical-json bytes.
        var input = new byte[8 + Encoding.UTF8.GetByteCount(canonical)];
        BitConverter.TryWriteBytes(input.AsSpan(0, 8), baseSeed);
        Encoding.UTF8.GetBytes(canonical, 0, canonical.Length, input, 8);
        var mixed = Blake2bHash.Hash(input, 16).Digest;
        // first 8 bytes folded to long.
        long derived = BitConverter.ToInt64(mixed, 0);
        // ensure non-negative for downstream Random users (which folded to int).
        if (derived == long.MinValue) derived = 0;
        derived = Math.Abs(derived);
        return new DerivedSeed(
            Value: derived,
            IntentDigest: ToHex(intentDigest),
            Reason: $"{Ns} base={baseSeed} intent={canonical} digest={ToHex(intentDigest)[..12]} derived={derived}");
    }

    private static string ToHex(byte[] b)
    {
        var sb = new StringBuilder(b.Length * 2);
        foreach (var x in b) sb.Append(x.ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }
}

/// <summary>
/// Deterministic translator from <see cref="IntentVector"/> to bounded
/// downstream parameter deltas. Bounds are tight enough that all
/// Phase-1–6 quality gates remain satisfied.
/// </summary>
public static class IntentTranslator
{
    private const string Ns = "VL.cog.cil.intent.xlat";

    public sealed record IntentDeltas(
        // ParallaxMarkovChain pacing bias: (-1..+1) where -1 favours
        // long held shots and +1 favours rapid cuts. ±0.4 cap.
        double ParallaxPaceBias,
        // ShotLanguageRewardWeights: emotional valence shift (-1..+1).
        // ±0.3 cap so kernel quality gates remain satisfied.
        double ShotLanguageWarmthBias,
        // Per-shot dwell-time multiplier in [0.7, 1.3] (slow/fast).
        double DwellTimeMultiplier,
        // Audience tag forwarded verbatim to OutcomePredictor.
        string AudienceTag,
        IReadOnlyList<string> Reasons);

    public static IntentDeltas Translate(IntentVector intent)
    {
        intent.Validated();

        double pace = intent.Pace switch
        {
            "slow"     => -0.4,
            "balanced" =>  0.0,
            "fast"     => +0.4,
            _ => 0.0,
        };
        double tone = intent.Tone switch
        {
            "warm"    => +0.3,
            "neutral" =>  0.0,
            "urgent"  => -0.3,
            _ => 0.0,
        };
        double dwell = intent.Pace switch
        {
            "slow"     => 1.3,
            "balanced" => 1.0,
            "fast"     => 0.7,
            _ => 1.0,
        };

        return new IntentDeltas(
            ParallaxPaceBias:       pace,
            ShotLanguageWarmthBias: tone,
            DwellTimeMultiplier:    dwell,
            AudienceTag:            intent.Audience,
            Reasons: new[]
            {
                $"{Ns}.pace pace={intent.Pace} bias={pace:F2} dwellMult={dwell:F2}",
                $"{Ns}.tone tone={intent.Tone} warmth={tone:F2}",
                $"{Ns}.audience audience={intent.Audience}",
            });
    }
}
