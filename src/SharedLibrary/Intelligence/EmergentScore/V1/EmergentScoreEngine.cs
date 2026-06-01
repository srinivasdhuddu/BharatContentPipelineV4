// Bharat Cinema OS · Tier 6.E38 · EmergentScoreEngine kernel.
//
// Pure-static deterministic mapping:
//   rasa-snapshot (9 channels) + genre + anchor
//   \u2192 dominant rasa (argmax)
//   \u2192 raga (table-driven)
//   \u2192 tala (genre + intensity)
//   \u2192 instrument (anchor cultural lane bias)
//   \u2192 envelope (genre + intensity)

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.GenrePolicy.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.EmergentScore.V1;

public static class EmergentScoreEngine
{
    public const string Ns = "cinema.score.emergent.engine";

    /// <summary>Canonical rasa \u2192 raga map (locked, classical alignment).</summary>
    public static readonly IReadOnlyDictionary<EmotionFieldId, RagaId> RasaToRaga =
        new Dictionary<EmotionFieldId, RagaId>
        {
            [EmotionFieldId.Karuna]    = RagaId.Bhairavi,
            [EmotionFieldId.Shringara] = RagaId.Yaman,
            [EmotionFieldId.Bhaya]     = RagaId.Bhairav,
            [EmotionFieldId.Adbhuta]   = RagaId.Marwa,
            [EmotionFieldId.Hasya]     = RagaId.Hindola,
            [EmotionFieldId.Vira]      = RagaId.Darbari,
            [EmotionFieldId.Shanta]    = RagaId.Bilawal,
            [EmotionFieldId.Bibhatsa]  = RagaId.Asavari,
            [EmotionFieldId.Rudra]     = RagaId.Malkauns,
        };

    public static EmotionalScoreDirective Derive(
        string beatId,
        LokaAnchor anchor,
        GenreId genre,
        IReadOnlyDictionary<EmotionFieldId, double> rasaSnapshot,
        double intensity,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(beatId)) throw new InvalidOperationException(Reason("beat-id-blank"));
        if (anchor is null) throw new InvalidOperationException(Reason("anchor-null"));
        if (!Enum.IsDefined(typeof(GenreId), genre)) throw new InvalidOperationException(Reason($"genre-undef|{genre}"));
        if (rasaSnapshot is null || rasaSnapshot.Count != 9) throw new InvalidOperationException(Reason("snapshot-not-9"));
        if (double.IsNaN(intensity) || double.IsInfinity(intensity) || intensity < 0.0 || intensity > 1.0)
            throw new InvalidOperationException(Reason($"intensity-oor|{intensity}"));

        double sum = 0.0;
        foreach (var (k, v) in rasaSnapshot)
        {
            if (!Enum.IsDefined(typeof(EmotionFieldId), k)) throw new InvalidOperationException(Reason($"rasa-undef|{k}"));
            if (double.IsNaN(v) || double.IsInfinity(v) || v < 0.0 || v > 1.0)
                throw new InvalidOperationException(Reason($"rasa-oor|{k}|{v}"));
            sum += v;
        }
        if (Math.Abs(sum - 1.0) > 1e-6) throw new InvalidOperationException(Reason($"snapshot-l1-not-1|{sum}"));

        // Dominant rasa: argmax with strict tie-break on enum ordinal (deterministic).
        var dominant = rasaSnapshot
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => (int)kv.Key)
            .First().Key;

        var raga = RasaToRaga[dominant];

        // Tala: genre + intensity drive selection (deterministic table).
        var tala = SelectTala(genre, intensity);

        // Instrument: anchor cultural lane biases the lead instrument.
        var instrument = SelectInstrument(anchor, dominant);

        // Envelope: genre + intensity drive tempo & dynamics.
        var envelope = BuildEnvelope(genre, intensity);

        var reasons = new List<string>
        {
            $"{Ns}/raga={raga}|dominant-rasa={dominant}",
            $"{Ns}/tala={tala}|genre={genre}|intensity={intensity:F4}",
            $"{Ns}/instrument={instrument}|anchor={anchor.Loka}|cultural-lane={anchor.CulturalLane}",
            $"{Ns}/envelope|tempo={envelope.TempoBpm}|attack={envelope.AttackMs}|sustain={envelope.SustainMs}|release={envelope.ReleaseMs}|dr={envelope.DynamicRange:F4}",
        };

        var draft = new EmotionalScoreDirective(
            Schema:                  EmotionalScoreDirective.SchemaTag,
            BeatId:                  beatId,
            AnchorRef:               anchor.Loka,
            Genre:                   genre,
            DominantRasa:            dominant,
            Raga:                    raga,
            Tala:                    tala,
            LeadInstrument:          instrument,
            Envelope:                envelope,
            ReasonTrace:             reasons,
            DirectiveHashBlake2bHex: "",
            SignatureHex:            "");
        var bytes = Canonical(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            DirectiveHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex            = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(EmotionalScoreDirective dir, BigInteger eExp, BigInteger n)
    {
        if (dir is null) return false;
        if (dir.Schema != EmotionalScoreDirective.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(dir.BeatId)) return false;
        if (!Enum.IsDefined(typeof(LokaAnchorId),    dir.AnchorRef)) return false;
        if (!Enum.IsDefined(typeof(GenreId),         dir.Genre)) return false;
        if (!Enum.IsDefined(typeof(EmotionFieldId),  dir.DominantRasa)) return false;
        if (!Enum.IsDefined(typeof(RagaId),          dir.Raga)) return false;
        if (!Enum.IsDefined(typeof(TalaId),          dir.Tala)) return false;
        if (!Enum.IsDefined(typeof(ScoreInstrumentId), dir.LeadInstrument)) return false;
        // Raga must agree with the canonical rasa table.
        if (RasaToRaga[dir.DominantRasa] != dir.Raga) return false;
        if (!EnvelopeInBounds(dir.Envelope)) return false;
        if (dir.ReasonTrace is null || dir.ReasonTrace.Count < EmotionalScoreDirective.MinReasonTraceCount) return false;

        var draft = dir with { DirectiveHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), dir.DirectiveHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(dir.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static TalaId SelectTala(GenreId genre, double intensity) => genre switch
    {
        GenreId.Devotional   => intensity >= 0.5 ? TalaId.Ektal    : TalaId.Adi,
        GenreId.Mythology    => intensity >= 0.5 ? TalaId.Chautal  : TalaId.Tintal,
        GenreId.Romance      => TalaId.Dadra,
        GenreId.Action       => intensity >= 0.6 ? TalaId.Jhaptal  : TalaId.Adi,
        GenreId.Tragedy      => TalaId.Rupaka,
        GenreId.Comedy       => TalaId.Keherwa,
        GenreId.Historical   => TalaId.Tintal,
        GenreId.Folktale     => TalaId.Keherwa,
        _                    => TalaId.Adi,
    };

    private static ScoreInstrumentId SelectInstrument(LokaAnchor anchor, EmotionFieldId dominant)
    {
        // Devotional rasas \u2192 Bansuri/Veena ; wrath rasas \u2192 Mridangam ;
        // contemplative \u2192 Sarangi/Tanpura ; joy \u2192 Sitar.
        return dominant switch
        {
            EmotionFieldId.Karuna    => ScoreInstrumentId.Sarangi,
            EmotionFieldId.Shringara => ScoreInstrumentId.Sitar,
            EmotionFieldId.Bhaya     => ScoreInstrumentId.Bansuri,
            EmotionFieldId.Adbhuta   => ScoreInstrumentId.Veena,
            EmotionFieldId.Hasya     => ScoreInstrumentId.Sitar,
            EmotionFieldId.Vira      => ScoreInstrumentId.Pakhawaj,
            EmotionFieldId.Shanta    => ScoreInstrumentId.Tanpura,
            EmotionFieldId.Bibhatsa  => ScoreInstrumentId.Sarangi,
            EmotionFieldId.Rudra     => ScoreInstrumentId.Mridangam,
            _                        => ScoreInstrumentId.Tanpura,
        };
    }

    private static ScoreEnvelope BuildEnvelope(GenreId genre, double intensity)
    {
        // Tempo: 60..160 lerp on intensity, then genre offset.
        int baseTempo = (int)Math.Round(60.0 + intensity * 100.0);
        int genreShift = genre switch
        {
            GenreId.Action     => +20,
            GenreId.Suspense   => +10,
            GenreId.Comedy     => +10,
            GenreId.Tragedy    => -20,
            GenreId.Devotional => -10,
            _                  => 0,
        };
        int tempo = Math.Clamp(baseTempo + genreShift, ScoreEnvelope.TempoMin, ScoreEnvelope.TempoMax);
        int attack   = (int)Math.Round(800.0 - intensity * 700.0);   // 100..800 ms
        int sustain  = (int)Math.Round(2_000.0 + intensity * 4_000.0); // 2..6 s
        int release  = (int)Math.Round(1_500.0 - intensity * 1_200.0); // 300..1500 ms
        double dr    = 0.3 + intensity * 0.6;                           // 0.3..0.9
        return new ScoreEnvelope(
            Math.Clamp(attack,  ScoreEnvelope.AttackMin,  ScoreEnvelope.AttackMax),
            Math.Clamp(sustain, ScoreEnvelope.SustainMin, ScoreEnvelope.SustainMax),
            Math.Clamp(release, ScoreEnvelope.ReleaseMin, ScoreEnvelope.ReleaseMax),
            Math.Clamp(dr,      ScoreEnvelope.DrMin,      ScoreEnvelope.DrMax),
            tempo);
    }

    private static bool EnvelopeInBounds(ScoreEnvelope e)
    {
        if (e is null) return false;
        if (e.AttackMs    < ScoreEnvelope.AttackMin    || e.AttackMs    > ScoreEnvelope.AttackMax)    return false;
        if (e.SustainMs   < ScoreEnvelope.SustainMin   || e.SustainMs   > ScoreEnvelope.SustainMax)   return false;
        if (e.ReleaseMs   < ScoreEnvelope.ReleaseMin   || e.ReleaseMs   > ScoreEnvelope.ReleaseMax)   return false;
        if (e.DynamicRange < ScoreEnvelope.DrMin       || e.DynamicRange > ScoreEnvelope.DrMax)       return false;
        if (e.TempoBpm    < ScoreEnvelope.TempoMin     || e.TempoBpm    > ScoreEnvelope.TempoMax)     return false;
        return true;
    }

    private static byte[] Canonical(EmotionalScoreDirective d)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", d.Schema);
            w.WriteString("beat",   d.BeatId);
            w.WriteNumber("anchor", (int)d.AnchorRef);
            w.WriteNumber("genre",  (int)d.Genre);
            w.WriteNumber("rasa",   (int)d.DominantRasa);
            w.WriteNumber("raga",   (int)d.Raga);
            w.WriteNumber("tala",   (int)d.Tala);
            w.WriteNumber("instr",  (int)d.LeadInstrument);
            w.WriteStartArray("env");
            w.WriteNumberValue(d.Envelope.AttackMs);
            w.WriteNumberValue(d.Envelope.SustainMs);
            w.WriteNumberValue(d.Envelope.ReleaseMs);
            w.WriteNumberValue(d.Envelope.DynamicRange);
            w.WriteNumberValue(d.Envelope.TempoBpm);
            w.WriteEndArray();
            w.WriteStartArray("reasons");
            foreach (var r in d.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
