// Bharat Master P0f — Pillar Symbol · SymbolLexicon pure-static service.
//
// Owns the seed lexicon (rain, mirror, fog, corridor, sunset, dust,
// threshold, empty-chair) and applies symbol tags to an
// EmotionalField so that downstream meaning layers (Attention
// Camera, Music Brain, Reflective Pass) consume one unified signal.
//
// Pure-static + stateless (Lock-Practice Charter rule #7). Ns =
// "cinema.symbol" echoed in every reason (charter rule #5).
// Determinism contract (charter rule #4): same input field + same
// tag list → byte-equal CanonicalJson → identical Blake2b →
// identical RSA signature. Tests prove the chain.
//
// HONEST SCOPE (charter rule #12): the lexicon is a frozen seed
// table. Project-level extension (custom symbols per story) is a
// separate, later concern — that surface lands in a future phase
// once Character Pressure Tensors (P0i) need per-character symbols.

using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using CinemaOS.Field;
using SharedLibrary.Intelligence.VideoLab;

namespace CinemaOS.Symbol;

/// <summary>
/// Pillar Symbol · pure-static lexicon + tag → field projection.
/// </summary>
public static class SymbolLexicon
{
    private const string Ns = "cinema.symbol";

    /// <summary>
    /// Frozen seed lexicon. Modifiers are signed deltas applied per
    /// <see cref="FieldAxis"/> when a tag with weight 1.0 lands on a
    /// cell — values in roughly [-0.4, +0.4] so a single symbol never
    /// dominates, but combined with field state it shifts the cell.
    /// Order MUST match <see cref="SymbolToken"/>.
    /// </summary>
    public static readonly ImmutableArray<SymbolMeaning> Seed =
        ImmutableArray.Create(
            // None — sentinel, zero modifiers, no motif.
            new SymbolMeaning(
                SymbolToken.None,
                ImmutableArray.Create<double>(0, 0, 0, 0, 0, 0, 0, 0),
                0.0,
                "motif.none"),

            // Rain — loss / cleansing: lifts Grief, dampens Joy,
            // small Hope (cleansing), small Calm (rhythm).
            new SymbolMeaning(
                SymbolToken.Rain,
                ImmutableArray.Create<double>(
                    /*Fear*/   0.05,
                    /*Hope*/   0.10,
                    /*Tension*/0.05,
                    /*Grief*/  0.30,
                    /*Wonder*/ 0.05,
                    /*Joy*/   -0.20,
                    /*Anger*/  0.00,
                    /*Calm*/   0.10),
                0.7,
                "motif.rain.cleansing"),

            // Mirror — identity / self-confrontation: lifts Tension
            // (self-judgement) and Wonder (recognition), dampens Joy.
            new SymbolMeaning(
                SymbolToken.Mirror,
                ImmutableArray.Create<double>(
                    0.10, 0.00, 0.25, 0.05, 0.20, -0.10, 0.00, 0.00),
                0.6,
                "motif.mirror.identity"),

            // Fog — uncertainty: lifts Fear+Tension, dampens Hope,
            // mild Wonder.
            new SymbolMeaning(
                SymbolToken.Fog,
                ImmutableArray.Create<double>(
                    0.25, -0.15, 0.20, 0.05, 0.10, -0.05, 0.00, -0.05),
                0.65,
                "motif.fog.uncertainty"),

            // Corridor — pressure / inevitability: lifts Fear+Tension
            // strongly, dampens Calm.
            new SymbolMeaning(
                SymbolToken.Corridor,
                ImmutableArray.Create<double>(
                    0.30, -0.05, 0.35, 0.05, 0.00, -0.05, 0.05, -0.20),
                0.75,
                "motif.corridor.pressure"),

            // Sunset — endings / passage: lifts Grief+Wonder+Calm,
            // mild Hope (renewal), dampens Anger.
            new SymbolMeaning(
                SymbolToken.Sunset,
                ImmutableArray.Create<double>(
                    0.00, 0.10, 0.00, 0.20, 0.25, 0.05, -0.10, 0.20),
                0.7,
                "motif.sunset.passage"),

            // Dust — decay / forgotten memory: lifts Grief, dampens
            // Joy+Hope, mild Tension (uncovered past).
            new SymbolMeaning(
                SymbolToken.Dust,
                ImmutableArray.Create<double>(
                    0.05, -0.15, 0.10, 0.25, 0.00, -0.15, 0.05, 0.00),
                0.55,
                "motif.dust.decay"),

            // Threshold — transition / decision: lifts Tension+Wonder,
            // mild Fear (unknown), mild Hope (possibility).
            new SymbolMeaning(
                SymbolToken.Threshold,
                ImmutableArray.Create<double>(
                    0.10, 0.10, 0.25, 0.00, 0.20, 0.00, 0.00, -0.05),
                0.6,
                "motif.threshold.transition"),

            // EmptyChair — absence / unresolved presence: lifts Grief
            // strongly, mild Fear, dampens Joy+Anger.
            new SymbolMeaning(
                SymbolToken.EmptyChair,
                ImmutableArray.Create<double>(
                    0.15, 0.00, 0.10, 0.35, 0.05, -0.20, -0.05, 0.00),
                0.65,
                "motif.empty_chair.absence"));

    /// <summary>
    /// Look up a meaning by token. Returns the <see cref="SymbolToken.None"/>
    /// sentinel for unknown tokens — callers should never see this in
    /// normal flow because the enum is closed, but the guard preserves
    /// determinism for forward-compatible bytes.
    /// </summary>
    public static SymbolMeaning Lookup(SymbolToken token)
    {
        var idx = (int)token;
        if (idx < 0 || idx >= Seed.Length)
        {
            return Seed[0];
        }
        return Seed[idx];
    }

    /// <summary>
    /// Project a list of symbol tags onto an emotional field. Each tag
    /// contributes <c>weight * meaning.FieldAxisModifiers[axis]</c> to
    /// its target cell's channel value, clamped to [0,1]. Pure;
    /// returns a new field. Unknown cell IDs are counted as misses.
    /// </summary>
    public static (EmotionalField Field, string Reason) Apply(
        EmotionalField field,
        ImmutableArray<SymbolTag> tags)
    {
        if (tags.IsDefaultOrEmpty)
        {
            return (field, $"{Ns}.apply.none");
        }
        var cellById = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < field.Cells.Length; i++)
        {
            cellById[field.Cells[i].CellId] = i;
        }
        var working = field.Cells.ToBuilder();
        var hits = 0;
        var misses = 0;
        for (var k = 0; k < tags.Length; k++)
        {
            var tag = tags[k];
            if (!cellById.TryGetValue(tag.CellId, out var idx))
            {
                misses++;
                continue;
            }
            var meaning = Lookup(tag.Token);
            var w = tag.Weight < 0 ? 0 : (tag.Weight > 1 ? 1 : tag.Weight);
            var cell = working[idx];
            var ch = cell.Channels.ToBuilder();
            for (var a = 0; a < ch.Count; a++)
            {
                var delta = w * meaning.FieldAxisModifiers[a];
                ch[a] = Clamp(ch[a] + delta, 0, 1);
            }
            working[idx] = cell with { Channels = ch.ToImmutable() };
            hits++;
        }
        return (
            field with { Cells = working.ToImmutable() },
            $"{Ns}.apply.hits={hits}.misses={misses}");
    }

    /// <summary>
    /// Canonical JSON encoding of a tag list. Used for ledger
    /// serialisation by downstream layers (P0g world tick) that want
    /// to sign the symbol overlay separately from the field.
    /// </summary>
    public static byte[] CanonicalJson(ImmutableArray<SymbolTag> tags)
    {
        var arr = tags.IsDefault
            ? ImmutableArray<SymbolTag>.Empty
            : tags;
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
            JsonSerializer.Serialize(w, arr, opts);
        }
        return ms.ToArray();
    }

    /// <summary>Blake2b-256 hex of a tag list's canonical JSON.</summary>
    public static string Blake2bHex(ImmutableArray<SymbolTag> tags)
    {
        var bytes = CanonicalJson(tags);
        var hash = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>
    /// Textbook-RSA signature over the canonical-JSON Blake2b digest.
    /// Mirrors the EmotionalFieldSolver / WorldStateLedger signing
    /// shape — same fixture triple (D=2753, E=17, N=3233) round-trips.
    /// </summary>
    public static string SignHex(
        ImmutableArray<SymbolTag> tags,
        BigInteger d,
        BigInteger n)
    {
        var bytes = CanonicalJson(tags);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return sig.ToString("X", CultureInfo.InvariantCulture);
    }

    /// <summary>Verify a signature for a tag list.</summary>
    public static bool VerifyHex(
        ImmutableArray<SymbolTag> tags,
        string signatureHex,
        BigInteger eExp,
        BigInteger n)
    {
        if (string.IsNullOrEmpty(signatureHex)) return false;
        var bytes = CanonicalJson(tags);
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
    /// Hex digest of the frozen seed lexicon itself. Stable across
    /// processes — downstream layers (and the Cinema-Sapient
    /// self-test in P0k) hash on this so any drift in the seed table
    /// causes a verdict change.
    /// </summary>
    public static string SeedDigestHex()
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
            JsonSerializer.Serialize(w, Seed, opts);
        }
        var hash = Blake2bHash.Hash(ms.ToArray(), 32);
        return Convert.ToHexString(hash.Digest);
    }

    private static double Clamp(double v, double lo, double hi) =>
        v < lo ? lo : (v > hi ? hi : v);
}
