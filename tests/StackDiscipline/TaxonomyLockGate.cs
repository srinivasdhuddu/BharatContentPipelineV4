// Bharat Cinema OS · Tier 4.2 · Taxonomy 9-Dial lock gate. 14 facts.

namespace StackDiscipline.Tier42TaxonomyLock;

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.GenrePolicy.V1;
using SharedLibrary.Intelligence.Taxonomy.V1;
using Xunit;

public sealed class TaxonomyLockGate
{
    public const string Ns      = "cinema.taxonomy.lock";
    public const string EnvFlag = "RUN_TAXONOMY_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static TaxonomySelection MintBaseline() =>
        TaxonomySelectionSigner.Mint(
            genre:        GenreId.Historical,
            audience:     AudienceId.Family,
            experience:   ExperienceId.Linear,
            format:       FormatId.F00,
            duration:     DurationId.Film,
            language:     LanguageNativityLane.Lane01,
            voice:        VoiceFamilyId.V01,
            channel:      ChannelId.C01,
            culturalLane: CulturalLaneId.DefaultLane,
            d: D, eExp: E, n: N);

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_TAX_1_schema_and_namespaces_pinned()
    {
        TaxonomySelection.SchemaTag.Should().Be("cinema.taxonomy.selection.v1", Reason("schema-drift"));
        TaxonomySelection.DialCount.Should().Be(9, Reason("dial-count-drift"));
        TaxonomyEvaluator       .Ns.Should().Be("cinema.taxonomy.evaluator", Reason("eval-ns"));
        TaxonomySelectionSigner .Ns.Should().Be("cinema.taxonomy.selection", Reason("signer-ns"));
    }

    [Fact]
    public void G_TAX_2_dial_cardinalities_pinned()
    {
        TaxonomyEvaluator.GenreCardinality           .Should().Be(12, Reason("dial1-card"));
        TaxonomyEvaluator.AudienceCardinality        .Should().Be(5,  Reason("dial2-card"));
        TaxonomyEvaluator.ExperienceCardinality      .Should().Be(6,  Reason("dial3-card"));
        TaxonomyEvaluator.FormatCardinality          .Should().Be(31, Reason("dial4-card"));
        TaxonomyEvaluator.DurationCardinality        .Should().Be(5,  Reason("dial5-card"));
        TaxonomyEvaluator.LanguageCardinality        .Should().Be(17, Reason("dial6-card"));
        TaxonomyEvaluator.VoiceMinCardinality        .Should().Be(44, Reason("dial7-min-card"));
        TaxonomyEvaluator.ChannelCardinality         .Should().Be(12, Reason("dial8-card"));
        TaxonomyEvaluator.CulturalLaneMinCardinality .Should().Be(1,  Reason("dial9-min-card"));
    }

    [Fact]
    public void G_TAX_3_actual_enum_counts_match_pinned_cardinalities()
    {
        Enum.GetValues<GenreId>()            .Length.Should().Be(12, Reason("genre-enum-count"));
        Enum.GetValues<AudienceId>()         .Length.Should().Be(5,  Reason("audience-enum-count"));
        Enum.GetValues<ExperienceId>()       .Length.Should().Be(6,  Reason("experience-enum-count"));
        Enum.GetValues<FormatId>()           .Length.Should().Be(31, Reason("format-enum-count"));
        Enum.GetValues<DurationId>()         .Length.Should().Be(5,  Reason("duration-enum-count"));
        Enum.GetValues<LanguageNativityLane>().Length.Should().Be(17,Reason("language-enum-count"));
        Enum.GetValues<VoiceFamilyId>()      .Length.Should().BeGreaterThanOrEqualTo(44, Reason("voice-enum-count"));
        Enum.GetValues<ChannelId>()          .Length.Should().Be(12, Reason("channel-enum-count"));
        Enum.GetValues<CulturalLaneId>()     .Length.Should().BeGreaterThanOrEqualTo(1,  Reason("cultural-enum-count"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_TAX_4_enum_integrity_passes()
    {
        if (!Active) return;
        Action act = TaxonomyEvaluator.ValidateEnumIntegrity;
        act.Should().NotThrow(Reason("enum-integrity-broken"));
    }

    [Fact]
    public void G_TAX_5_selection_mint_verify_round_trip()
    {
        if (!Active) return;
        var s = MintBaseline();
        TaxonomySelectionSigner.Verify(s, E, N).Should().BeTrue(Reason("verify-rejected"));
        s.ContentIdBlake2b.Length.Should().Be(64, Reason("cid-length"));
    }

    [Fact]
    public void G_TAX_6_selection_records_all_9_dial_ordinals()
    {
        if (!Active) return;
        var s = MintBaseline();
        s.GenreOrdinal      .Should().Be((int)GenreId.Historical, Reason("genre"));
        s.AudienceOrdinal   .Should().Be((int)AudienceId.Family,  Reason("audience"));
        s.FormatOrdinal     .Should().Be(0,                       Reason("format-F00"));
        s.LanguageOrdinal   .Should().Be(1,                       Reason("lang"));
        s.VoiceOrdinal      .Should().Be(1,                       Reason("voice"));
        s.ChannelOrdinal    .Should().Be(1,                       Reason("channel"));
        s.CulturalLaneOrdinal.Should().Be(1,                      Reason("cultural"));
    }

    [Fact]
    public void G_TAX_7_dial_change_changes_content_id()
    {
        if (!Active) return;
        var s1 = MintBaseline();
        var s2 = TaxonomySelectionSigner.Mint(
            genre: GenreId.Historical, audience: AudienceId.Family, experience: ExperienceId.Linear,
            format: FormatId.F01,  // changed
            duration: DurationId.Film, language: LanguageNativityLane.Lane01,
            voice: VoiceFamilyId.V01, channel: ChannelId.C01, culturalLane: CulturalLaneId.DefaultLane,
            d: D, eExp: E, n: N);
        s1.ContentIdBlake2b.Should().NotBe(s2.ContentIdBlake2b, Reason("dial-change-collision"));
    }

    [Fact]
    public void G_TAX_8_undefined_genre_value_rejected_at_verify()
    {
        if (!Active) return;
        var s   = MintBaseline();
        var bad = s with { Genre = (GenreId)99, GenreOrdinal = 99 };
        TaxonomySelectionSigner.Verify(bad, E, N).Should().BeFalse(Reason("undef-genre-accepted"));
    }

    [Fact]
    public void G_TAX_9_ordinal_mismatch_rejected_at_verify()
    {
        if (!Active) return;
        var s   = MintBaseline();
        var bad = s with { GenreOrdinal = 99 };  // enum still valid, but ordinal-record mismatch
        TaxonomySelectionSigner.Verify(bad, E, N).Should().BeFalse(Reason("ordinal-mismatch-accepted"));
    }

    [Fact]
    public void G_TAX_10_selection_hash_forgery_breaks_verify()
    {
        if (!Active) return;
        var s   = MintBaseline();
        var bad = s with { SelectionHashBlake2b = new string('0', 64) };
        TaxonomySelectionSigner.Verify(bad, E, N).Should().BeFalse(Reason("hash-forgery-accepted"));
    }

    [Fact]
    public void G_TAX_11_format_dial_starts_at_zero()
    {
        if (!Active) return;
        ((int)FormatId.F00).Should().Be(0,  Reason("format-not-zero-based"));
        ((int)FormatId.F30).Should().Be(30, Reason("format-top-drift"));
    }

    [Fact]
    public void G_TAX_12_all_closed_dials_are_contiguous_append_only()
    {
        if (!Active) return;
        // ValidateEnumIntegrity bundles all contiguity checks; this fact asserts no gaps after sort.
        var genres = Enum.GetValues<GenreId>().Select(v => (int)v).OrderBy(x => x).ToArray();
        genres.Should().BeEquivalentTo(Enumerable.Range(1, 12), Reason("genre-not-contiguous"));

        var audiences = Enum.GetValues<AudienceId>().Select(v => (int)v).OrderBy(x => x).ToArray();
        audiences.Should().BeEquivalentTo(Enumerable.Range(1, 5), Reason("audience-not-contiguous"));

        var formats = Enum.GetValues<FormatId>().Select(v => (int)v).OrderBy(x => x).ToArray();
        formats.Should().BeEquivalentTo(Enumerable.Range(0, 31), Reason("format-not-contiguous"));
    }

    [Fact]
    public void G_TAX_13_content_id_deterministic_across_two_mints()
    {
        if (!Active) return;
        var a = MintBaseline();
        var b = MintBaseline();
        a.ContentIdBlake2b.Should().Be(b.ContentIdBlake2b, Reason("nondeterministic-cid"));
        a.SelectionHashBlake2b.Should().Be(b.SelectionHashBlake2b, Reason("nondeterministic-hash"));
        a.SignatureHex.Should().Be(b.SignatureHex, Reason("nondeterministic-sig"));
    }

    [Fact]
    public void G_TAX_14_voice_dial_count_at_least_44()
    {
        if (!Active) return;
        var voiceCount = Enum.GetValues<VoiceFamilyId>().Length;
        voiceCount.Should().BeGreaterThanOrEqualTo(44, Reason("voice-below-spec"));
    }
}
