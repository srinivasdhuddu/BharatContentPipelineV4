// Bharat Cinema OS · Tier 4.2 · TaxonomyEvaluator + selection signer.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.GenrePolicy.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Taxonomy.V1;

public static class TaxonomyEvaluator
{
    public const string Ns = "cinema.taxonomy.evaluator";

    // Canonical dial cardinalities (closed dials only).
    public const int GenreCardinality          = 12;
    public const int AudienceCardinality       = 5;
    public const int ExperienceCardinality     = 6;
    public const int FormatCardinality         = 31;
    public const int DurationCardinality       = 5;
    public const int LanguageCardinality       = 17;
    public const int VoiceMinCardinality       = 44;
    public const int ChannelCardinality        = 12;
    public const int CulturalLaneMinCardinality = 1;

    public static void ValidateEnumIntegrity()
    {
        AssertContiguous("Genre",        Enum.GetValues<GenreId>()             .Select(v => (int)v).ToArray(), startAt: 1,  expected: GenreCardinality);
        AssertContiguous("Audience",     Enum.GetValues<AudienceId>()          .Select(v => (int)v).ToArray(), startAt: 1,  expected: AudienceCardinality);
        AssertContiguous("Experience",   Enum.GetValues<ExperienceId>()        .Select(v => (int)v).ToArray(), startAt: 1,  expected: ExperienceCardinality);
        AssertContiguous("Format",       Enum.GetValues<FormatId>()            .Select(v => (int)v).ToArray(), startAt: 0,  expected: FormatCardinality);
        AssertContiguous("Duration",     Enum.GetValues<DurationId>()          .Select(v => (int)v).ToArray(), startAt: 1,  expected: DurationCardinality);
        AssertContiguous("Language",     Enum.GetValues<LanguageNativityLane>().Select(v => (int)v).ToArray(), startAt: 1,  expected: LanguageCardinality);
        AssertContiguous("Channel",      Enum.GetValues<ChannelId>()           .Select(v => (int)v).ToArray(), startAt: 1,  expected: ChannelCardinality);

        // Open dials: voice ≥ 44, cultural ≥ 1, both append-only (contiguous starting at 1).
        var voiceValues = Enum.GetValues<VoiceFamilyId>().Select(v => (int)v).ToArray();
        if (voiceValues.Length < VoiceMinCardinality)
            throw new InvalidOperationException(Reason($"voice-below-min|{voiceValues.Length}<{VoiceMinCardinality}"));
        AssertContiguous("Voice", voiceValues, startAt: 1, expected: voiceValues.Length);

        var culturalValues = Enum.GetValues<CulturalLaneId>().Select(v => (int)v).ToArray();
        if (culturalValues.Length < CulturalLaneMinCardinality)
            throw new InvalidOperationException(Reason($"cultural-lane-below-min|{culturalValues.Length}<{CulturalLaneMinCardinality}"));
        AssertContiguous("CulturalLane", culturalValues, startAt: 1, expected: culturalValues.Length);
    }

    public static void ValidateSelectionStructure(TaxonomySelection s)
    {
        if (s.Schema != TaxonomySelection.SchemaTag)
            throw new InvalidOperationException(Reason($"selection-schema-drift|{s.Schema}"));
        Match("genre",     (int)s.Genre,         s.GenreOrdinal);
        Match("audience",  (int)s.Audience,      s.AudienceOrdinal);
        Match("experience",(int)s.Experience,    s.ExperienceOrdinal);
        Match("format",    (int)s.Format,        s.FormatOrdinal);
        Match("duration",  (int)s.Duration,      s.DurationOrdinal);
        Match("language",  (int)s.Language,      s.LanguageOrdinal);
        Match("voice",     (int)s.Voice,         s.VoiceOrdinal);
        Match("channel",   (int)s.Channel,       s.ChannelOrdinal);
        Match("cultural",  (int)s.CulturalLane,  s.CulturalLaneOrdinal);

        if (!Enum.IsDefined(typeof(GenreId),              s.Genre))        throw new InvalidOperationException(Reason($"genre-undef|{s.Genre}"));
        if (!Enum.IsDefined(typeof(AudienceId),           s.Audience))     throw new InvalidOperationException(Reason($"audience-undef|{s.Audience}"));
        if (!Enum.IsDefined(typeof(ExperienceId),         s.Experience))   throw new InvalidOperationException(Reason($"experience-undef|{s.Experience}"));
        if (!Enum.IsDefined(typeof(FormatId),             s.Format))       throw new InvalidOperationException(Reason($"format-undef|{s.Format}"));
        if (!Enum.IsDefined(typeof(DurationId),           s.Duration))     throw new InvalidOperationException(Reason($"duration-undef|{s.Duration}"));
        if (!Enum.IsDefined(typeof(LanguageNativityLane), s.Language))     throw new InvalidOperationException(Reason($"language-undef|{s.Language}"));
        if (!Enum.IsDefined(typeof(VoiceFamilyId),        s.Voice))        throw new InvalidOperationException(Reason($"voice-undef|{s.Voice}"));
        if (!Enum.IsDefined(typeof(ChannelId),            s.Channel))      throw new InvalidOperationException(Reason($"channel-undef|{s.Channel}"));
        if (!Enum.IsDefined(typeof(CulturalLaneId),       s.CulturalLane)) throw new InvalidOperationException(Reason($"cultural-undef|{s.CulturalLane}"));
    }

    private static void Match(string name, int enumOrd, int recordOrd)
    {
        if (enumOrd != recordOrd)
            throw new InvalidOperationException(Reason($"{name}-ordinal-mismatch|{enumOrd}|{recordOrd}"));
    }

    private static void AssertContiguous(string name, int[] values, int startAt, int expected)
    {
        if (values.Length != expected)
            throw new InvalidOperationException(Reason($"{name}-cardinality|{values.Length}!={expected}"));
        Array.Sort(values);
        for (var i = 0; i < values.Length; i++)
        {
            if (values[i] != startAt + i)
                throw new InvalidOperationException(Reason($"{name}-not-contiguous|at-index={i}|got={values[i]}|expected={startAt + i}"));
        }
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class TaxonomySelectionSigner
{
    public const string Ns = "cinema.taxonomy.selection";

    public static string ComputeContentId(TaxonomySelection s)
    {
        var key = string.Join("|", new[]
        {
            s.GenreOrdinal,         s.AudienceOrdinal, s.ExperienceOrdinal,
            s.FormatOrdinal,        s.DurationOrdinal, s.LanguageOrdinal,
            s.VoiceOrdinal,         s.ChannelOrdinal,  s.CulturalLaneOrdinal,
        }.Select(o => o.ToString(CultureInfo.InvariantCulture)));
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32).Digest);
    }

    public static TaxonomySelection Mint(
        GenreId genre,
        AudienceId audience,
        ExperienceId experience,
        FormatId format,
        DurationId duration,
        LanguageNativityLane language,
        VoiceFamilyId voice,
        ChannelId channel,
        CulturalLaneId culturalLane,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        TaxonomyEvaluator.ValidateEnumIntegrity();

        var draftNoIds = new TaxonomySelection(
            Schema:              TaxonomySelection.SchemaTag,
            Genre:               genre,        GenreOrdinal:       (int)genre,
            Audience:            audience,     AudienceOrdinal:    (int)audience,
            Experience:          experience,   ExperienceOrdinal:  (int)experience,
            Format:              format,       FormatOrdinal:      (int)format,
            Duration:            duration,     DurationOrdinal:    (int)duration,
            Language:            language,     LanguageOrdinal:    (int)language,
            Voice:               voice,        VoiceOrdinal:       (int)voice,
            Channel:             channel,      ChannelOrdinal:     (int)channel,
            CulturalLane:        culturalLane, CulturalLaneOrdinal:(int)culturalLane,
            ContentIdBlake2b:    "",
            SelectionHashBlake2b:"",
            SignatureHex:        "");
        TaxonomyEvaluator.ValidateSelectionStructure(draftNoIds);

        var draft = draftNoIds with { ContentIdBlake2b = ComputeContentId(draftNoIds) };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            SelectionHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(TaxonomySelection s, BigInteger eExp, BigInteger n)
    {
        if (s is null) return false;
        if (s.Schema != TaxonomySelection.SchemaTag) return false;
        try
        {
            TaxonomyEvaluator.ValidateEnumIntegrity();
            TaxonomyEvaluator.ValidateSelectionStructure(s);
        }
        catch { return false; }
        if (!string.Equals(ComputeContentId(s), s.ContentIdBlake2b, StringComparison.Ordinal)) return false;

        var draft = s with { SelectionHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), s.SelectionHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(s.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(TaxonomySelection s)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",     s.Schema);
            w.WriteString("content_id", s.ContentIdBlake2b);
            w.WriteNumber("genre",      s.GenreOrdinal);
            w.WriteNumber("audience",   s.AudienceOrdinal);
            w.WriteNumber("experience", s.ExperienceOrdinal);
            w.WriteNumber("format",     s.FormatOrdinal);
            w.WriteNumber("duration",   s.DurationOrdinal);
            w.WriteNumber("language",   s.LanguageOrdinal);
            w.WriteNumber("voice",      s.VoiceOrdinal);
            w.WriteNumber("channel",    s.ChannelOrdinal);
            w.WriteNumber("cultural",   s.CulturalLaneOrdinal);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }
}
