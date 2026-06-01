// Bharat Master P0e — Pillar Field · EmotionalFieldSolver pure-static service.
//
// Per CINEMA_OS_BROTHER_VISION_2026.md §1 layer 3 + §3 Add-on A:
// propagate an 8-channel emotional pressure field across world cells
// so that downstream meaning layers (Memory Gravity, Cinematic
// Gravity Tensor, Attention Camera, Music Brain, Reflective Pass)
// can read a single canonical source of "how does the world feel
// here right now".
//
// Pure-static + stateless (Lock-Practice Charter rule #7). All state
// lives in caller-supplied EmotionalField records; this class only
// computes things. Determinism contract (charter rule #4): same
// inputs → byte-equal CanonicalJson → identical Blake2b digest →
// identical RSA signature. Tests prove the chain end-to-end.
//
// Reason-trace namespace: cinema.field.emotion.

using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace CinemaOS.Field;

/// <summary>
/// Pillar Field · pure-static 8-channel emotional-field solver. Provides
/// impulse injection, single-step diffusion, canonical-JSON serialisation,
/// Blake2b digest and textbook-RSA sign/verify against the charter
/// fixture triple (D=2753, E=17, N=3233).
/// </summary>
public static class EmotionalFieldSolver
{
    private const string Ns = "cinema.field.emotion";

    /// <summary>Number of channels in <see cref="FieldAxis"/>.</summary>
    public const int ChannelCount = 8;

    /// <summary>
    /// Build a zero-initialised field on a 1-D ring of <paramref name="cellCount"/>
    /// cells. <paramref name="decay"/> is clamped to [0,1];
    /// <paramref name="propagation"/> to [0,0.5] so that
    /// (self + 2·neighbour) cannot exceed 1 per step.
    /// </summary>
    public static EmotionalField Empty(
        DateTimeOffset timestampUtc,
        int cellCount,
        double decay,
        double propagation)
    {
        if (cellCount <= 0)
        {
            // Determinism: a zero-cell field is still a legal canonical
            // shape — empty cells array, never null.
            return new EmotionalField(
                timestampUtc, ImmutableArray<FieldCell>.Empty,
                Clamp(decay, 0, 1), Clamp(propagation, 0, 0.5));
        }
        var b = ImmutableArray.CreateBuilder<FieldCell>(cellCount);
        var zero = ImmutableArray.CreateRange(
            System.Linq.Enumerable.Repeat(0.0, ChannelCount));
        for (var i = 0; i < cellCount; i++)
        {
            b.Add(new FieldCell(
                CellId: i.ToString("D4", CultureInfo.InvariantCulture),
                Channels: zero));
        }
        return new EmotionalField(
            timestampUtc, b.ToImmutable(),
            Clamp(decay, 0, 1), Clamp(propagation, 0, 0.5));
    }

    /// <summary>
    /// Inject a list of impulses into the field. Each impulse is added
    /// to its target cell on its axis, then clamped to [0,1]. Pure;
    /// returns a new field, never mutates the input.
    /// </summary>
    public static (EmotionalField Field, string Reason) ApplyImpulses(
        EmotionalField field,
        ImmutableArray<FieldImpulse> impulses)
    {
        if (impulses.IsDefaultOrEmpty)
        {
            return (field, $"{Ns}.impulses.none");
        }
        var cellById = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < field.Cells.Length; i++)
        {
            cellById[field.Cells[i].CellId] = i;
        }
        var working = field.Cells.ToBuilder();
        var hits = 0;
        var misses = 0;
        for (var k = 0; k < impulses.Length; k++)
        {
            var imp = impulses[k];
            if (!cellById.TryGetValue(imp.CellId, out var idx))
            {
                misses++;
                continue;
            }
            var cell = working[idx];
            var ch = cell.Channels.ToBuilder();
            var axisIdx = (int)imp.Axis;
            ch[axisIdx] = Clamp(ch[axisIdx] + imp.Magnitude, 0, 1);
            working[idx] = cell with { Channels = ch.ToImmutable() };
            hits++;
        }
        return (
            field with { Cells = working.ToImmutable() },
            $"{Ns}.impulses.applied.hits={hits}.misses={misses}");
    }

    /// <summary>
    /// Single-step ring diffusion. For each cell i and each channel a:
    ///   v'[i,a] = (1 - decay) * ((1 - 2p) * v[i,a]
    ///                          + p * v[i-1,a]
    ///                          + p * v[i+1,a])
    /// Pure; returns a new field. Cell IDs preserved.
    /// </summary>
    public static (EmotionalField Field, string Reason) Propagate(
        EmotionalField field)
    {
        var n = field.Cells.Length;
        if (n == 0)
        {
            return (field, $"{Ns}.propagate.empty");
        }
        var p = field.Propagation;
        var self = 1.0 - 2.0 * p;
        var decay = 1.0 - field.Decay;
        var b = ImmutableArray.CreateBuilder<FieldCell>(n);
        for (var i = 0; i < n; i++)
        {
            var prev = field.Cells[(i - 1 + n) % n].Channels;
            var here = field.Cells[i].Channels;
            var next = field.Cells[(i + 1) % n].Channels;
            var ch = ImmutableArray.CreateBuilder<double>(ChannelCount);
            for (var a = 0; a < ChannelCount; a++)
            {
                var mixed = self * here[a] + p * prev[a] + p * next[a];
                ch.Add(Clamp(decay * mixed, 0, 1));
            }
            b.Add(field.Cells[i] with { Channels = ch.ToImmutable() });
        }
        return (
            field with { Cells = b.ToImmutable() },
            $"{Ns}.propagate.step.cells={n}.decay={field.Decay:F4}.p={p:F4}");
    }

    /// <summary>
    /// Canonical JSON encoding of the field. Deterministic UTF-8 bytes —
    /// mirrors <see cref="CinemaOS.Pcr.WorldStateLedger.CanonicalJson"/>
    /// for shape consistency across the substrate.
    /// </summary>
    public static byte[] CanonicalJson(EmotionalField field)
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
    public static string Blake2bHex(EmotionalField field)
    {
        var bytes = CanonicalJson(field);
        var hash = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>
    /// Textbook-RSA signature over the canonical-JSON Blake2b digest.
    /// Mirrors <see cref="CinemaOS.Pcr.WorldStateLedger.SignHex"/> so
    /// the same fixture triple (D=2753, E=17, N=3233) round-trips.
    /// </summary>
    public static string SignHex(
        EmotionalField field,
        BigInteger d,
        BigInteger n)
    {
        var bytes = CanonicalJson(field);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return sig.ToString("X", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Verify a previously generated signature against a field. Returns
    /// <c>true</c> iff the textbook-RSA verification recovers the
    /// canonical-JSON Blake2b digest modulo <paramref name="n"/>.
    /// </summary>
    public static bool VerifyHex(
        EmotionalField field,
        string signatureHex,
        BigInteger eExp,
        BigInteger n)
    {
        if (string.IsNullOrEmpty(signatureHex)) return false;
        var bytes = CanonicalJson(field);
        var hash = Blake2bHash.Hash(bytes, 32);
        var expected = new BigInteger(
            hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse(
            "0" + signatureHex,
            NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expected;
    }

    /// <summary>
    /// Look up a single channel's clamped value for the given cell. Used
    /// by downstream layers (Music Brain, Attention Camera) to read the
    /// field without re-serialising it.
    /// </summary>
    public static double Read(
        EmotionalField field,
        string cellId,
        FieldAxis axis)
    {
        for (var i = 0; i < field.Cells.Length; i++)
        {
            if (string.Equals(field.Cells[i].CellId, cellId, StringComparison.Ordinal))
            {
                return field.Cells[i].Channels[(int)axis];
            }
        }
        return 0.0;
    }

    private static double Clamp(double v, double lo, double hi) =>
        v < lo ? lo : (v > hi ? hi : v);
}
