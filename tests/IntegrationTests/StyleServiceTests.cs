using SharedLibrary.Enums;
using StyleService.Models;
using StyleService.Services;

namespace IntegrationTests;

/// <summary>Slice 3 unit tests for the StyleService domain (resolver + matcher).</summary>
public class StyleServiceTests
{
    private static (IStyleProfileRegistry reg, IStyleResolver resolver, IStyleMatcher matcher) NewSut()
    {
        var reg = new BharatBootstrapStyleProfileRegistry();
        return (reg, new StyleResolver(reg), new HeuristicStyleMatcher());
    }

    // ── Registry ────────────────────────────────────────────────────────────

    [Fact]
    public void Registry_ships_expected_seeded_presets()
    {
        var (reg, _, _) = NewSut();
        var ids = reg.All.Select(p => p.Profile.Id).ToArray();

        ids.Should().Contain(new[]
        {
            "warm_rural_cartoon_flat",
            "noir_urban_ink",
            "epic_mythic_painterly",
            "kids_bright_storybook",
            "documentary_muted_realist"
        });
        reg.All.Should().OnlyContain(p => !string.IsNullOrWhiteSpace(p.Profile.PromptSuffix));
        reg.All.Should().OnlyContain(p => p.Profile.ContentHash.StartsWith("preset:"));
    }

    // ── Resolver ────────────────────────────────────────────────────────────

    [Fact]
    public void Resolver_respects_explicit_override()
    {
        var (_, r, _) = NewSut();
        var res = r.Resolve(new ResolveStyleRequest { Override = "noir_urban_ink" });
        res.ChosenPresetId.Should().Be("noir_urban_ink");
        res.Reasons.Should().Contain(s => s.Contains("override", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Resolver_picks_mythic_for_mythology_niche()
    {
        var (_, r, _) = NewSut();
        var res = r.Resolve(new ResolveStyleRequest { Niche = Niche.HinduPhilosophy, Mood = "epic" });
        res.ChosenPresetId.Should().Be("epic_mythic_painterly");
    }

    [Fact]
    public void Resolver_falls_back_to_default_when_no_affinity()
    {
        var (_, r, _) = NewSut();
        var res = r.Resolve(new ResolveStyleRequest { Mood = "utterly_unknown_mood" });
        res.ChosenPresetId.Should().Be("warm_rural_cartoon_flat");
        res.Reasons.Should().Contain(s => s.Contains("default", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Resolver_is_deterministic_for_same_input()
    {
        var (_, r, _) = NewSut();
        var req = new ResolveStyleRequest { Niche = Niche.IndianHistory };
        var a = r.Resolve(req).ChosenPresetId;
        var b = r.Resolve(req).ChosenPresetId;
        a.Should().Be(b);
    }

    [Fact]
    public void Resolver_ignores_unknown_override_and_falls_back_to_rules()
    {
        var (_, r, _) = NewSut();
        var res = r.Resolve(new ResolveStyleRequest { Override = "does_not_exist", Niche = Niche.HinduPhilosophy });
        res.ChosenPresetId.Should().Be("epic_mythic_painterly");
        res.Reasons.Should().Contain(s => s.Contains("not found", StringComparison.OrdinalIgnoreCase));
    }

    // ── Matcher ─────────────────────────────────────────────────────────────

    [Fact]
    public void Matcher_rewards_signature_tag_hits()
    {
        var (reg, _, m) = NewSut();
        var preset = reg.ById("warm_rural_cartoon_flat")!;

        var cand = new CandidateAsset
        {
            Tags = new[] { "warm", "rural", "village", "bullock" },
            PaletteHex = new[] { "#E8C79A", "#C98B5C", "#8E5A3A" }
        };
        var score = m.Score(cand, preset);
        score.TagMatch.Should().BeGreaterThan(0.4);
        score.PaletteMatch.Should().BeGreaterThan(0.8);
        score.StyleMatch.Should().BeGreaterThan(0.6);
        score.Engine.Should().Be("heuristic-v1");
    }

    [Fact]
    public void Matcher_penalises_off_palette_candidates()
    {
        var (reg, _, m) = NewSut();
        var warm = reg.ById("warm_rural_cartoon_flat")!;

        var offPalette = new CandidateAsset
        {
            Tags = new[] { "noir", "neon" },
            PaletteHex = new[] { "#000000", "#00FFFF", "#FF00FF" }
        };
        var score = m.Score(offPalette, warm);
        score.TagMatch.Should().BeLessThan(0.2);
        score.StyleMatch.Should().BeLessThan(0.5);
    }

    [Fact]
    public void Matcher_returns_zero_palette_when_candidate_palette_empty()
    {
        var (reg, _, m) = NewSut();
        var preset = reg.ById("noir_urban_ink")!;
        var cand = new CandidateAsset { Tags = new[] { "noir" }, PaletteHex = Array.Empty<string>() };

        var score = m.Score(cand, preset);
        score.PaletteMatch.Should().Be(0.0);
        score.Reasons.Should().Contain(s => s.Contains("palette", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Matcher_clamps_score_into_unit_interval()
    {
        var (reg, _, m) = NewSut();
        var preset = reg.ById("kids_bright_storybook")!;

        // Perfect candidate: every signature tag and exact palette.
        var cand = new CandidateAsset
        {
            Tags = preset.SignatureTags.ToArray(),
            PaletteHex = preset.ReferencePaletteRgb
                .Select(rgb => "#" + rgb.ToString("X6")).ToArray()
        };
        var score = m.Score(cand, preset);
        score.StyleMatch.Should().BeLessOrEqualTo(1.0);
        score.StyleMatch.Should().BeGreaterThan(0.95);
    }
}
