// Bharat Master P0h — Pillar CCG · Cinematic Gravity Tensor builder.
//
// Brother's layer 10 made real (and the Add-on A I added to the
// vision doc). Per-cell scalar Γ_i ∈ [0,1] over the world, defined as
//
//   Γ_i = w1·EmotionalConvergence_i
//       + w2·SymbolicResonance_i
//       + w3·SpatialHarmony_i
//       + w4·MemoryDensity_i
//
// where w1+w2+w3+w4 are renormalised to sum to 1, and each component
// is clamped [0,1]. The Attention Camera (P0h) then picks argmax Γ
// as the focus cell, so the camera DERIVES from layers 3-5 instead
// of being a hand-coded rule table.
//
// Pure-static + stateless (Lock-Practice Charter rule #7).
// Ns = "cinema.ccg.attention" echoed in every reason (charter #5).
// Determinism contract: same input → byte-equal canonical JSON →
// identical Blake2b → identical RSA signature.
//
// HONEST SCOPE (charter rule #12): components are deliberately
// simple, defensible scalars. Tuning the weights against real
// audience traces is a P0k Reflective-Pass concern, not this phase.

using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using CinemaOS.Field;
using CinemaOS.Symbol;
using CinemaOS.World;
using SharedLibrary.Intelligence.VideoLab;

namespace CinemaOS.Ccg;

/// <summary>
/// Pillar CCG · pure-static Cinematic Gravity Tensor builder.
/// </summary>
public static class GravityTensorBuilder
{
    private const string Ns = "cinema.ccg.attention";

    /// <summary>
    /// Build the tensor from one tick's inputs. Components and Γ are
    /// clamped to [0,1]; component weights are renormalised before
    /// the linear combination so callers cannot accidentally inflate
    /// Γ above 1 by passing a weight triple that sums to > 1.
    /// </summary>
    public static CinematicGravityTensor Build(GravityTensorInput input)
    {
        var n = input.Field.Cells.Length;
        var (w1, w2, w3, w4) = Renormalise(
            input.WeightEmotional,
            input.WeightSymbolic,
            input.WeightSpatial,
            input.WeightMemory);

        // 1. Per-cell symbol-tag weight (raw — clamping happens later).
        var symbolRaw = new double[n];
        if (!input.SymbolTags.IsDefault)
        {
            var cellIdx = IndexByCellId(input.Field);
            for (var k = 0; k < input.SymbolTags.Length; k++)
            {
                var tag = input.SymbolTags[k];
                if (cellIdx.TryGetValue(tag.CellId, out var idx))
                {
                    var w = tag.Weight < 0 ? 0 : (tag.Weight > 1 ? 1 : tag.Weight);
                    var meaning = SymbolLexicon.Lookup(tag.Token);
                    symbolRaw[idx] += w * meaning.MoodIntensity;
                }
            }
        }

        // 2. Per-cell gravity-bound weight (sum of bound nodes' weights).
        var memoryRaw = new double[n];
        if (!input.GravityBindings.IsDefault)
        {
            var cellIdx = IndexByCellId(input.Field);
            for (var k = 0; k < input.GravityBindings.Length; k++)
            {
                var (target, cellId) = input.GravityBindings[k];
                if (!cellIdx.TryGetValue(cellId, out var idx)) continue;
                var node = MemoryGravityMap.Lookup(input.Gravity, target);
                if (node is null) continue;
                memoryRaw[idx] += node.Weight;
            }
        }

        // 3. Spatial harmony — 1 minus mean abs diff vs ring neighbours.
        //    Computed below per cell.

        var cells = ImmutableArray.CreateBuilder<GravityCell>(n);
        for (var i = 0; i < n; i++)
        {
            var here = input.Field.Cells[i].Channels;
            var convergence = EmotionalConvergence(here);
            var symbolic = Clamp01(symbolRaw[i]);
            var harmony = SpatialHarmony(input.Field, i);
            var memory = Clamp01(memoryRaw[i] / MemoryGravityMap.MaxWeight);
            var gamma = Clamp01(
                w1 * convergence + w2 * symbolic + w3 * harmony + w4 * memory);
            cells.Add(new GravityCell(
                CellId: input.Field.Cells[i].CellId,
                EmotionalConvergence: convergence,
                SymbolicResonance: symbolic,
                SpatialHarmony: harmony,
                MemoryDensity: memory,
                Gamma: gamma));
        }

        return new CinematicGravityTensor(
            TimestampUtc: input.Timestamp,
            Cells: cells.ToImmutable(),
            WeightEmotional: w1,
            WeightSymbolic: w2,
            WeightSpatial: w3,
            WeightMemory: w4);
    }

    /// <summary>
    /// Convergence ∈ [0,1] for one cell — high when the channels are
    /// strongly active AND aligned on one or two axes. We use
    /// max-channel × magnitude-fraction, which rewards both "this
    /// cell is loud" and "this cell is loud on a single emotion".
    /// </summary>
    public static double EmotionalConvergence(ImmutableArray<double> channels)
    {
        var sum = 0.0;
        var max = 0.0;
        for (var a = 0; a < channels.Length; a++)
        {
            sum += channels[a];
            if (channels[a] > max) max = channels[a];
        }
        if (sum <= 0) return 0;
        var dominance = max / sum;          // ∈ (0, 1], 1 = one channel only.
        var magnitude = Clamp01(sum / channels.Length);
        return Clamp01(dominance * magnitude * channels.Length);
    }

    /// <summary>
    /// Spatial harmony at cell i ∈ [0,1] = 1 − mean(|here − neighbours|)
    /// per channel. Ring topology mirrors EmotionalFieldSolver.
    /// </summary>
    public static double SpatialHarmony(EmotionalField field, int i)
    {
        var n = field.Cells.Length;
        if (n <= 1) return 1.0;
        var here = field.Cells[i].Channels;
        var prev = field.Cells[(i - 1 + n) % n].Channels;
        var next = field.Cells[(i + 1) % n].Channels;
        var sum = 0.0;
        for (var a = 0; a < here.Length; a++)
        {
            sum += Math.Abs(here[a] - prev[a]) + Math.Abs(here[a] - next[a]);
        }
        var mean = sum / (2.0 * here.Length);
        return Clamp01(1.0 - mean);
    }

    /// <summary>Canonical JSON of the whole tensor.</summary>
    public static byte[] CanonicalJson(CinematicGravityTensor tensor)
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
            JsonSerializer.Serialize(w, tensor, opts);
        }
        return ms.ToArray();
    }

    /// <summary>Blake2b-256 hex of the tensor's canonical JSON.</summary>
    public static string Blake2bHex(CinematicGravityTensor tensor)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(tensor), 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>Textbook-RSA sign — fixture triple round-trips.</summary>
    public static string SignHex(
        CinematicGravityTensor tensor, BigInteger d, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(tensor), 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return sig.ToString("X", CultureInfo.InvariantCulture);
    }

    /// <summary>Verify a tensor signature.</summary>
    public static bool VerifyHex(
        CinematicGravityTensor tensor, string signatureHex, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(signatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(tensor), 32);
        var expected = new BigInteger(
            hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse(
            "0" + signatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expected;
    }

    private static Dictionary<string, int> IndexByCellId(EmotionalField field)
    {
        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < field.Cells.Length; i++)
        {
            map[field.Cells[i].CellId] = i;
        }
        return map;
    }

    private static (double, double, double, double) Renormalise(
        double a, double b, double c, double d)
    {
        var na = a < 0 ? 0 : a;
        var nb = b < 0 ? 0 : b;
        var nc = c < 0 ? 0 : c;
        var nd = d < 0 ? 0 : d;
        var s = na + nb + nc + nd;
        if (s <= 0) return (0.25, 0.25, 0.25, 0.25);
        return (na / s, nb / s, nc / s, nd / s);
    }

    private static double Clamp01(double v) =>
        v < 0 ? 0 : (v > 1 ? 1 : v);
}
