using SharedLibrary.Enums;
using SharedLibrary.Models.World;

namespace StyleService.Services;

/// <summary>
/// A seeded preset. Carries the public <see cref="StyleProfile"/> plus the
/// enrichment the heuristic matcher needs (reference palette + signature tags).
/// </summary>
public sealed record StyleProfilePreset(
    StyleProfile Profile,
    IReadOnlyList<int> ReferencePaletteRgb,   // e.g. 0xE0B96A
    IReadOnlyList<string> SignatureTags,      // tags the profile strongly prefers
    IReadOnlyList<string> NicheAffinity,      // Niche names (strings to avoid hard dep)
    IReadOnlyList<string> MoodAffinity);      // e.g. "warm", "tense"

/// <summary>Read-only registry of seeded presets. Singleton, thread-safe.</summary>
public interface IStyleProfileRegistry
{
    IReadOnlyList<StyleProfilePreset> All { get; }
    StyleProfilePreset? ById(string id);
}

// N18 Phase U Wave U.5: signed bootstrap-default style-profile registry
// for the universal Cinema OS substrate. Ships 5 universal style families
// (warm rural cartoon, noir ink, mythic painterly, kids storybook,
// documentary realist) bound to niches via `NicheAffinity` strings — NOT
// pilot-Hindu hardcoded narrative. Tenants override the seam at the
// composition root via `AddBharatStyleSeams()` last-registration-wins.
//
// Ns: cinema.style.profile.bootstrap
public sealed class BharatBootstrapStyleProfileRegistry : IStyleProfileRegistry
{
    private readonly Dictionary<string, StyleProfilePreset> _byId;

    public BharatBootstrapStyleProfileRegistry()
    {
        var presets = new[]
        {
            Make(
                id: "warm_rural_cartoon_flat",
                artStyle: "cartoon_flat",
                palette: "warm_earthy",
                line: "clean_bold",
                texture: "matte",
                suffix: "warm earthy palette, cartoon flat shading, clean bold outlines, matte textures, rural Indian aesthetic",
                negative: "photorealistic, neon, grunge, cyberpunk",
                rgb: new[] { 0xE8C79A, 0xC98B5C, 0x8E5A3A, 0x5E3A2A, 0xA3C27E, 0xF2E1B3 },
                sig: new[] { "warm", "earthy", "rural", "village", "farm", "bullock", "temple", "festival" },
                niches: new[] { nameof(Niche.IndianCulture), nameof(Niche.MoralStories), nameof(Niche.SocialInspiration) },
                moods: new[] { "warm", "devotional", "nostalgic", "hopeful" }),

            Make(
                id: "noir_urban_ink",
                artStyle: "ink_noir",
                palette: "noir_cyan",
                line: "heavy_ink",
                texture: "paper_grain",
                suffix: "noir ink illustration, high contrast, cyan-teal highlights, heavy ink lines, paper grain",
                negative: "pastel, bright saturated, cartoon flat",
                rgb: new[] { 0x0A0A12, 0x1A1F2B, 0x2F3A4D, 0x4A6A88, 0x7FB8C9, 0xCFE2EA },
                sig: new[] { "noir", "urban", "mystery", "crime", "neon", "night", "city" },
                niches: new[] { nameof(Niche.TechForBharat) },
                moods: new[] { "tense", "mysterious", "dark" }),

            Make(
                id: "epic_mythic_painterly",
                artStyle: "painterly",
                palette: "mythic_gold",
                line: "soft_blend",
                texture: "oil_paint",
                suffix: "painterly mythic illustration, dramatic rim light, gold and saffron palette, soft edges, cinematic",
                negative: "flat cartoon, neon, glitch, low effort",
                rgb: new[] { 0x1B0F08, 0x3A2210, 0x7A4A1E, 0xD39A3A, 0xF2D26B, 0xF5ECD2 },
                sig: new[] { "epic", "mythic", "divine", "temple", "battle", "glow", "aura", "god", "goddess" },
                niches: new[] { nameof(Niche.HinduPhilosophy), nameof(Niche.VedasAndUpanishads), nameof(Niche.HinduScriptureLongForm) },
                moods: new[] { "epic", "devotional", "triumphant" }),

            Make(
                id: "kids_bright_storybook",
                artStyle: "storybook",
                palette: "candy_bright",
                line: "soft_round",
                texture: "watercolor",
                suffix: "children's storybook illustration, bright candy palette, soft rounded shapes, watercolor textures, friendly",
                negative: "horror, gritty, photorealistic, violence, dark",
                rgb: new[] { 0xFFD166, 0xEF476F, 0x06D6A0, 0x118AB2, 0xFFF3B0, 0x8338EC },
                sig: new[] { "kids", "friendly", "animal", "adventure", "play", "smile" },
                niches: new[] { nameof(Niche.MoralStories) },
                moods: new[] { "cheerful", "playful", "warm" }),

            Make(
                id: "documentary_muted_realist",
                artStyle: "semi_realist",
                palette: "muted_earth",
                line: "pencil_light",
                texture: "paper",
                suffix: "semi-realistic documentary illustration, muted earth palette, light pencil outlines, restrained, informative",
                negative: "neon, fantasy, over-saturated, cartoon",
                rgb: new[] { 0x3D3A34, 0x6E6A5F, 0x9E9584, 0xC7BBA6, 0xE5DBC8, 0x6A7F55 },
                sig: new[] { "documentary", "historical", "science", "facts", "archival" },
                niches: new[] { nameof(Niche.IndianHistory), nameof(Niche.TechForBharat) },
                moods: new[] { "informative", "calm", "serious" })
        };

        _byId = presets.ToDictionary(p => p.Profile.Id, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<StyleProfilePreset> All => _byId.Values.ToArray();

    public StyleProfilePreset? ById(string id) =>
        id is not null && _byId.TryGetValue(id, out var p) ? p : null;

    // ── helper ──────────────────────────────────────────────────────────────
    private static StyleProfilePreset Make(
        string id, string artStyle, string palette, string line, string texture,
        string suffix, string negative,
        int[] rgb, string[] sig, string[] niches, string[] moods)
    {
        // ContentHash seeded from id — presets are versioned by their id.
        var profile = new StyleProfile(
            Id: id,
            ArtStyle: artStyle,
            ColorPalette: palette,
            LineStyle: line,
            TextureStyle: texture,
            PromptSuffix: suffix,
            NegativePrompt: negative,
            ContentHash: "preset:" + id);

        return new StyleProfilePreset(profile, rgb, sig, niches, moods);
    }
}
