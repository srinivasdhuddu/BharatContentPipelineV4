// Bharat Master P0j — Pillar Music · MotifLibrary pure-static.
//
// Owns the palette container, canonical-JSON encoding, Blake2b hash
// and textbook-RSA sign/verify for the motif library itself. Also
// provides a small Default() palette of eight motifs (one per
// FieldAxis) so downstream phases and tests have a deterministic
// starting point WITHOUT any SaaS dependency.
//
// Pure-static + stateless (Lock-Practice Charter rule #7).
// Ns = "cinema.music.motif" echoed in every reason (charter #5).
// Determinism contract: same input → byte-equal canonical JSON →
// identical Blake2b → identical RSA signature.

using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using CinemaOS.Field;
using SharedLibrary.Intelligence.VideoLab;

namespace CinemaOS.Music;

/// <summary>
/// Pillar Music · pure-static motif-library service.
/// </summary>
public static class MotifLibrary
{
    private const string Ns = "cinema.music.motif";

    /// <summary>Empty palette stamped with the given id.</summary>
    public static MusicalPalette Empty(string paletteId) =>
        new(paletteId, ImmutableArray<MotifDna>.Empty);

    /// <summary>
    /// Add a motif. Intervals are reduced modulo 12; tonality is
    /// lower-cased ordinal; BaseTempoBpm is clamped to [20, 240];
    /// BaseDynamics is clamped to [0, 1]. Pure; returns a new palette.
    /// </summary>
    public static (MusicalPalette Palette, string Reason) WithMotif(
        MusicalPalette palette, MotifDna motif)
    {
        var intervals = ImmutableArray.CreateBuilder<int>();
        if (!motif.IntervalsSemitones.IsDefault)
        {
            for (var i = 0; i < motif.IntervalsSemitones.Length; i++)
            {
                var v = ((motif.IntervalsSemitones[i] % 12) + 12) % 12;
                intervals.Add(v);
            }
        }
        var clean = new MotifDna(
            MotifId: motif.MotifId,
            Tonality: (motif.Tonality ?? string.Empty).ToLowerInvariant(),
            AxisAffinity: motif.AxisAffinity,
            IntervalsSemitones: intervals.ToImmutable(),
            GestureContour: motif.GestureContour.IsDefault
                ? ImmutableArray<int>.Empty
                : motif.GestureContour,
            BaseTempoBpm: Clamp(motif.BaseTempoBpm, 20, 240),
            BaseDynamics: Clamp01(motif.BaseDynamics));
        return (
            palette with { Motifs = palette.Motifs.Add(clean) },
            $"{Ns}.added.id={motif.MotifId}.axis={motif.AxisAffinity}");
    }

    /// <summary>
    /// Default palette — eight owned motifs, one per FieldAxis.
    /// Deliberately simple, deliberately ours.
    /// </summary>
    public static MusicalPalette Default()
    {
        var p = Empty("cinema.music.default");
        p = WithMotif(p, new MotifDna(
            "fear.tremor",   "minor", FieldAxis.Fear,
            ImmutableArray.Create(0, 1, 3, 5),
            ImmutableArray.Create(0, -1, -2, -1),
            BaseTempoBpm: 64,  BaseDynamics: 0.30)).Palette;
        p = WithMotif(p, new MotifDna(
            "hope.dawn",     "major", FieldAxis.Hope,
            ImmutableArray.Create(0, 2, 4, 7, 9),
            ImmutableArray.Create(0, 1, 2, 1),
            BaseTempoBpm: 88,  BaseDynamics: 0.55)).Palette;
        p = WithMotif(p, new MotifDna(
            "tension.coil",  "modal", FieldAxis.Tension,
            ImmutableArray.Create(0, 1, 4, 6),
            ImmutableArray.Create(0, 0, 1, 0, -1, 0),
            BaseTempoBpm: 96,  BaseDynamics: 0.60)).Palette;
        p = WithMotif(p, new MotifDna(
            "grief.still",   "minor", FieldAxis.Grief,
            ImmutableArray.Create(0, 3, 5),
            ImmutableArray.Create(0, -1, -2),
            BaseTempoBpm: 52,  BaseDynamics: 0.35)).Palette;
        p = WithMotif(p, new MotifDna(
            "wonder.arc",    "major", FieldAxis.Wonder,
            ImmutableArray.Create(0, 2, 4, 7, 11),
            ImmutableArray.Create(0, 1, 2, 3, 2, 1),
            BaseTempoBpm: 80,  BaseDynamics: 0.50)).Palette;
        p = WithMotif(p, new MotifDna(
            "joy.bound",     "major", FieldAxis.Joy,
            ImmutableArray.Create(0, 2, 4, 5, 7, 9),
            ImmutableArray.Create(0, 1, 2, 1, 2, 3),
            BaseTempoBpm: 112, BaseDynamics: 0.65)).Palette;
        p = WithMotif(p, new MotifDna(
            "anger.brass",   "modal", FieldAxis.Anger,
            ImmutableArray.Create(0, 3, 5, 7, 10),
            ImmutableArray.Create(0, 2, 1, 3, 2),
            BaseTempoBpm: 120, BaseDynamics: 0.85)).Palette;
        p = WithMotif(p, new MotifDna(
            "calm.river",    "drone", FieldAxis.Calm,
            ImmutableArray.Create(0, 5, 7),
            ImmutableArray.Create(0, 0, 0),
            BaseTempoBpm: 60,  BaseDynamics: 0.40)).Palette;
        return p;
    }

    /// <summary>
    /// Find the motif with the strongest <see cref="MotifDna.AxisAffinity"/>
    /// match. If multiple motifs share the same axis, pick the one
    /// with the lowest MotifId by ordinal. Returns <c>null</c> if the
    /// palette is empty.
    /// </summary>
    public static MotifDna? PickForAxis(MusicalPalette palette, FieldAxis axis)
    {
        if (palette.Motifs.Length == 0) return null;
        MotifDna? best = null;
        for (var i = 0; i < palette.Motifs.Length; i++)
        {
            var m = palette.Motifs[i];
            if (m.AxisAffinity != axis) continue;
            if (best is null ||
                string.CompareOrdinal(m.MotifId, best.MotifId) < 0)
            {
                best = m;
            }
        }
        if (best is not null) return best;

        // Fallback — first motif by MotifId ordinal.
        best = palette.Motifs[0];
        for (var i = 1; i < palette.Motifs.Length; i++)
        {
            if (string.CompareOrdinal(
                    palette.Motifs[i].MotifId, best.MotifId) < 0)
            {
                best = palette.Motifs[i];
            }
        }
        return best;
    }

    /// <summary>Canonical JSON of the palette.</summary>
    public static byte[] CanonicalJson(MusicalPalette palette)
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
            JsonSerializer.Serialize(w, palette, opts);
        }
        return ms.ToArray();
    }

    /// <summary>Blake2b-256 hex of the palette's canonical JSON.</summary>
    public static string Blake2bHex(MusicalPalette palette)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(palette), 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>Textbook-RSA sign — fixture triple round-trips.</summary>
    public static string SignHex(
        MusicalPalette palette, BigInteger d, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(palette), 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return sig.ToString("X", CultureInfo.InvariantCulture);
    }

    /// <summary>Verify a previously generated signature.</summary>
    public static bool VerifyHex(
        MusicalPalette palette, string signatureHex,
        BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(signatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(palette), 32);
        var expected = new BigInteger(
            hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse(
            "0" + signatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expected;
    }

    private static double Clamp(double v, double lo, double hi) =>
        v < lo ? lo : (v > hi ? hi : v);

    private static double Clamp01(double v) =>
        v < 0 ? 0 : (v > 1 ? 1 : v);
}
