// Bharat Master P0g — Pillar World · MemoryGravityMap pure-static service.
//
// Brother's layer 5: objects/rooms accumulate emotional history, the
// camera will later slow there without being told. This service is
// the storage primitive — gravity nodes are scalar weights per
// target with a dominant axis label. The Attention Camera (P0h) and
// Reflective Pass (P0k) will consume this map.
//
// Pure-static + stateless (Lock-Practice Charter rule #7).
// Ns = "cinema.world.gravity" echoed in every reason (charter #5).
//
// Honest scope (charter #12): the deposit model is intentionally
// simple — sum the cell's channel values, take argmax for dominant
// axis, add (sum * contribution) to the node weight, clamp [0, 8].
// Per-axis weighted policies (e.g. grief decays slower than joy)
// land later with P0i Character Pressure Tensor.

using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using CinemaOS.Field;
using SharedLibrary.Intelligence.VideoLab;

namespace CinemaOS.World;

/// <summary>
/// Pillar World · pure-static gravity-map service.
/// </summary>
public static class MemoryGravityMap
{
    private const string Ns = "cinema.world.gravity";

    /// <summary>Maximum scalar weight per node (clamp ceiling).</summary>
    public const double MaxWeight = 8.0;

    /// <summary>Empty gravity field.</summary>
    public static MemoryGravityField Empty() =>
        new(ImmutableArray<GravityNode>.Empty);

    /// <summary>
    /// Deposit emotional weight onto a target from a specific cell of
    /// the emotional field. <paramref name="contribution"/> scales the
    /// channel-sum before adding (typically 0.25..1.0). Returns the
    /// updated gravity field — caller drives ordering.
    /// </summary>
    public static (MemoryGravityField Field, string Reason) Deposit(
        MemoryGravityField gravity,
        string targetPath,
        EmotionalField field,
        string cellId,
        double contribution,
        string sceneId)
    {
        if (string.IsNullOrWhiteSpace(targetPath))
        {
            return (gravity, $"{Ns}.deposit.skip.no_target");
        }
        var cellIdx = IndexOfCell(field, cellId);
        if (cellIdx < 0)
        {
            return (gravity, $"{Ns}.deposit.miss.cell={cellId}");
        }
        var channels = field.Cells[cellIdx].Channels;
        var sum = 0.0;
        var maxAxis = FieldAxis.Calm;
        var maxV = -1.0;
        for (var a = 0; a < channels.Length; a++)
        {
            sum += channels[a];
            if (channels[a] > maxV)
            {
                maxV = channels[a];
                maxAxis = (FieldAxis)a;
            }
        }
        var c = contribution < 0 ? 0 : (contribution > 1 ? 1 : contribution);
        var delta = sum * c;
        var idx = IndexOfNode(gravity, targetPath);
        var nodes = gravity.Nodes.IsDefault
            ? ImmutableArray<GravityNode>.Empty.ToBuilder()
            : gravity.Nodes.ToBuilder();
        if (idx < 0)
        {
            nodes.Add(new GravityNode(
                targetPath,
                Clamp(delta, 0, MaxWeight),
                maxAxis,
                sceneId));
        }
        else
        {
            var prior = nodes[idx];
            var newWeight = Clamp(prior.Weight + delta, 0, MaxWeight);
            // Dominant axis re-elected only if the incoming delta's
            // dominant channel is at least as large as the prior weight
            // contribution — otherwise the historical dominant stays.
            var dom = maxV >= prior.Weight ? maxAxis : prior.DominantAxis;
            nodes[idx] = prior with
            {
                Weight = newWeight,
                DominantAxis = dom,
                LastSceneId = sceneId,
            };
        }
        return (
            new MemoryGravityField(nodes.ToImmutable()),
            $"{Ns}.deposit.target={targetPath}.delta={delta:F4}.dominant={maxAxis}");
    }

    /// <summary>
    /// Tick every node's weight down by <paramref name="decay"/>
    /// (clamped [0,1]). Nodes that fall to 0 are NOT removed — their
    /// existence still carries narrative meaning (something happened
    /// there once). Returns the new gravity field.
    /// </summary>
    public static (MemoryGravityField Field, string Reason) Decay(
        MemoryGravityField gravity,
        double decay)
    {
        var d = decay < 0 ? 0 : (decay > 1 ? 1 : decay);
        if (gravity.Nodes.IsDefaultOrEmpty)
        {
            return (Empty(), $"{Ns}.decay.empty.d={d:F4}");
        }
        var nodes = gravity.Nodes.ToBuilder();
        for (var i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            nodes[i] = n with { Weight = Clamp(n.Weight * (1 - d), 0, MaxWeight) };
        }
        return (
            new MemoryGravityField(nodes.ToImmutable()),
            $"{Ns}.decay.count={nodes.Count}.d={d:F4}");
    }

    /// <summary>
    /// Look up a node by target path. Returns <c>null</c> if absent.
    /// </summary>
    public static GravityNode? Lookup(MemoryGravityField gravity, string targetPath)
    {
        var i = IndexOfNode(gravity, targetPath);
        return i < 0 ? null : gravity.Nodes[i];
    }

    /// <summary>Canonical JSON encoding of the gravity field.</summary>
    public static byte[] CanonicalJson(MemoryGravityField gravity)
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
            JsonSerializer.Serialize(w, gravity, opts);
        }
        return ms.ToArray();
    }

    /// <summary>Blake2b-256 hex of the canonical JSON.</summary>
    public static string Blake2bHex(MemoryGravityField gravity)
    {
        var bytes = CanonicalJson(gravity);
        var hash = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>
    /// Textbook-RSA signature over the canonical-JSON Blake2b digest.
    /// Same fixture triple (D=2753, E=17, N=3233) as the rest of the
    /// Cinema OS meaning stack.
    /// </summary>
    public static string SignHex(MemoryGravityField gravity, BigInteger d, BigInteger n)
    {
        var bytes = CanonicalJson(gravity);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return sig.ToString("X", CultureInfo.InvariantCulture);
    }

    /// <summary>Verify a signature for the gravity field.</summary>
    public static bool VerifyHex(
        MemoryGravityField gravity, string signatureHex, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(signatureHex)) return false;
        var bytes = CanonicalJson(gravity);
        var hash = Blake2bHash.Hash(bytes, 32);
        var expected = new BigInteger(
            hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse(
            "0" + signatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expected;
    }

    private static int IndexOfNode(MemoryGravityField g, string targetPath)
    {
        if (g.Nodes.IsDefaultOrEmpty) return -1;
        for (var i = 0; i < g.Nodes.Length; i++)
        {
            if (string.Equals(g.Nodes[i].TargetPath, targetPath, StringComparison.Ordinal))
            {
                return i;
            }
        }
        return -1;
    }

    private static int IndexOfCell(EmotionalField f, string cellId)
    {
        for (var i = 0; i < f.Cells.Length; i++)
        {
            if (string.Equals(f.Cells[i].CellId, cellId, StringComparison.Ordinal))
            {
                return i;
            }
        }
        return -1;
    }

    private static double Clamp(double v, double lo, double hi) =>
        v < lo ? lo : (v > hi ? hi : v);
}
