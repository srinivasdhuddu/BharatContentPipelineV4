// Bharat Master P0i — Pillar CPF · CharacterPressureSolver pure-static.
//
// Brother's "Character as Emotional Pressure Field" made real
// (CINEMA_OS_BROTHER_VISION_2026.md §1 doc 7 + §4 row P0i).
//
// What it does:
//   1. Holds an immutable per-scene pressure field — N characters,
//      8 axes each, plus a graph of directed (Tension, Affinity)
//      relations.
//   2. Solves three scalar summaries per scene:
//        • DominantAxis  = argmax over a of Σ_c Pressures[c,a]
//                          (tie-break: lowest enum index)
//        • Polarisation  = population stddev of pressures across
//                          characters on the DominantAxis,
//                          rescaled to [0,1] via the maximum stddev
//                          possible for an [0,1] vector of length N.
//        • Imbalance     = clamp01(Polarisation × (0.5 + relationPolarity))
//                          where relationPolarity ∈ [0,1] defaults
//                          to 0.5 (so no relations ⇒ Imbalance =
//                          Polarisation), and is lifted by mean
//                          Tension and depressed by mean Affinity.
//   3. Canonical JSON + Blake2b-256 + textbook-RSA sign/verify
//      against the charter fixture triple (D=2753, E=17, N=3233).
//
// Pure-static + stateless (Lock-Practice Charter rule #7).
// Ns = "cinema.cpf.pressure" echoed in every reason (charter #5).
// Determinism contract: same input → byte-equal canonical JSON →
// identical Blake2b → identical RSA signature.
//
// HONEST SCOPE (charter rule #12): the pressure→summary reduction
// is deliberately a simple, defensible linear+stddev mix. Tuning
// against real character interaction traces is a P0k Reflective
// Pass concern, not this phase.

using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace CinemaOS.Cpf;

/// <summary>
/// Pillar CPF · pure-static scene pressure solver.
/// </summary>
public static class CharacterPressureSolver
{
    private const string Ns = "cinema.cpf.pressure";

    /// <summary>Number of channels in <see cref="CharacterPressureAxis"/>.</summary>
    public const int AxisCount = 8;

    /// <summary>
    /// Build a zero-character, zero-relation scene field stamped at
    /// <paramref name="timestampUtc"/>. Imbalance/Polarisation are
    /// zero and DominantAxis defaults to <see cref="CharacterPressureAxis.Desire"/>
    /// (lowest enum index).
    /// </summary>
    public static ScenePressureField Empty(DateTimeOffset timestampUtc) =>
        new(
            TimestampUtc: timestampUtc,
            Characters: ImmutableArray<CharacterPressure>.Empty,
            Relations: ImmutableArray<CharacterRelation>.Empty,
            Imbalance: 0.0,
            Polarisation: 0.0,
            DominantAxis: CharacterPressureAxis.Desire);

    /// <summary>
    /// Add a character to the scene. Pressures are normalised to an
    /// 8-vector with each value clamped to [0,1]; MemoryGravity and
    /// CinematicInfluence are clamped to [0,1] as well. Pure; returns
    /// a new field. Does NOT re-solve — call <see cref="Solve"/>.
    /// </summary>
    public static (ScenePressureField Field, string Reason) WithCharacter(
        ScenePressureField field, CharacterPressure character)
    {
        var pressures = Normalise(character.Pressures);
        var clean = new CharacterPressure(
            CharacterId: character.CharacterId,
            Pressures: pressures,
            MemoryGravity: Clamp01(character.MemoryGravity),
            CinematicInfluence: Clamp01(character.CinematicInfluence));
        var next = field with { Characters = field.Characters.Add(clean) };
        return (next, $"{Ns}.character.added.id={character.CharacterId}");
    }

    /// <summary>
    /// Add a directed relation. Tension and Affinity are clamped to
    /// [0,1]. Pure; returns a new field. Does NOT re-solve.
    /// </summary>
    public static (ScenePressureField Field, string Reason) WithRelation(
        ScenePressureField field, CharacterRelation relation)
    {
        var clean = new CharacterRelation(
            FromId: relation.FromId,
            ToId: relation.ToId,
            Tension: Clamp01(relation.Tension),
            Affinity: Clamp01(relation.Affinity));
        var next = field with { Relations = field.Relations.Add(clean) };
        return (
            next,
            $"{Ns}.relation.added.from={relation.FromId}.to={relation.ToId}");
    }

    /// <summary>
    /// Resolve Imbalance, Polarisation and DominantAxis from the
    /// current characters + relations. Pure; returns a new field.
    /// </summary>
    public static (ScenePressureField Field, string Reason) Solve(
        ScenePressureField field)
    {
        var c = field.Characters.Length;
        if (c == 0)
        {
            var empty = field with
            {
                Imbalance = 0.0,
                Polarisation = 0.0,
                DominantAxis = CharacterPressureAxis.Desire,
            };
            return (empty, $"{Ns}.solve.empty");
        }

        // 1. Per-axis sums across characters → DominantAxis (lowest index tie-break).
        var sums = new double[AxisCount];
        for (var i = 0; i < c; i++)
        {
            var p = field.Characters[i].Pressures;
            for (var a = 0; a < AxisCount; a++) sums[a] += p[a];
        }
        var dominantIdx = 0;
        var bestSum = sums[0];
        for (var a = 1; a < AxisCount; a++)
        {
            if (sums[a] > bestSum)
            {
                bestSum = sums[a];
                dominantIdx = a;
            }
        }
        var dominant = (CharacterPressureAxis)dominantIdx;

        // 2. Polarisation = stddev of pressures across characters on
        //    the dominant axis, rescaled to [0,1] via max stddev for
        //    N values in [0,1]. For N≥2 the maximum stddev (popn) is
        //    0.5 — achieved by half at 0 and half at 1.
        var mean = sums[dominantIdx] / c;
        var variance = 0.0;
        for (var i = 0; i < c; i++)
        {
            var d = field.Characters[i].Pressures[dominantIdx] - mean;
            variance += d * d;
        }
        variance /= c;
        var stddev = Math.Sqrt(variance);
        var polarisation = c <= 1 ? 0.0 : Clamp01(stddev / 0.5);

        // 3. Relation polarity ∈ [0,1] — neutral 0.5 default, lifted
        //    by tension, depressed by affinity. No relations ⇒ 0.5.
        var relationPolarity = 0.5;
        if (field.Relations.Length > 0)
        {
            var sumT = 0.0;
            var sumA = 0.0;
            for (var k = 0; k < field.Relations.Length; k++)
            {
                sumT += field.Relations[k].Tension;
                sumA += field.Relations[k].Affinity;
            }
            var meanT = sumT / field.Relations.Length;
            var meanA = sumA / field.Relations.Length;
            relationPolarity = Clamp01(0.5 + 0.5 * (meanT - meanA));
        }

        // 4. Imbalance = polarisation × (0.5 + relationPolarity), clamped.
        var imbalance = Clamp01(polarisation * (0.5 + relationPolarity));

        var solved = field with
        {
            Imbalance = imbalance,
            Polarisation = polarisation,
            DominantAxis = dominant,
        };
        return (
            solved,
            $"{Ns}.solve.cells={c}.axis={dominant}.pol={polarisation:F4}.imb={imbalance:F4}");
    }

    /// <summary>Canonical JSON of the scene pressure field.</summary>
    public static byte[] CanonicalJson(ScenePressureField field)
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
            JsonSerializer.Serialize(w, field, opts);
        }
        return ms.ToArray();
    }

    /// <summary>Blake2b-256 hex of the field's canonical JSON.</summary>
    public static string Blake2bHex(ScenePressureField field)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(field), 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>Textbook-RSA sign — fixture triple round-trips.</summary>
    public static string SignHex(
        ScenePressureField field, BigInteger d, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(field), 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return sig.ToString("X", CultureInfo.InvariantCulture);
    }

    /// <summary>Verify a previously generated signature.</summary>
    public static bool VerifyHex(
        ScenePressureField field, string signatureHex,
        BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(signatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(field), 32);
        var expected = new BigInteger(
            hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse(
            "0" + signatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expected;
    }

    /// <summary>
    /// Read one character's pressure on one axis, clamped [0,1].
    /// Returns 0 if the character is not present.
    /// </summary>
    public static double Read(
        ScenePressureField field,
        string characterId,
        CharacterPressureAxis axis)
    {
        for (var i = 0; i < field.Characters.Length; i++)
        {
            if (string.Equals(
                field.Characters[i].CharacterId, characterId,
                StringComparison.Ordinal))
            {
                return Clamp01(field.Characters[i].Pressures[(int)axis]);
            }
        }
        return 0.0;
    }

    private static ImmutableArray<double> Normalise(ImmutableArray<double> raw)
    {
        var b = ImmutableArray.CreateBuilder<double>(AxisCount);
        for (var a = 0; a < AxisCount; a++)
        {
            var v = !raw.IsDefault && a < raw.Length ? raw[a] : 0.0;
            b.Add(Clamp01(v));
        }
        return b.ToImmutable();
    }

    private static double Clamp01(double v) =>
        v < 0 ? 0 : (v > 1 ? 1 : v);
}
