// Bharat Cinema OS · N21 Wave N21.2 — NoirUrban style-profile registry tenant.
//
// Second concrete `IStyleProfileRegistry` tenant alongside the
// universal-substrate `BharatBootstrapStyleProfileRegistry`. Ships a
// single noir-urban style preset whose `NicheAffinity` references
// the string-keyed `"noir-urban"` slug introduced by the U.4 seam
// evolution in N20 Wave N20.2 — proving that the U.5 seam accepts a
// non-Hindu / non-Indian-rooted style preset without any edit to
// the bootstrap registry, the seam interface, or
// `AddBharatStyleSeams()`. Tenants compose this registry at the
// composition root via the existing last-registration-wins DI
// semantic (see `AddBharatStyleSeams` source).
//
// Honest scope (vow #12): a single preset is sufficient to prove
// N=2 for the seam. Additional noir-urban presets are a content-
// library question, not a substrate-universality question.
//
// Ns: cinema.style.profile.noir-urban

using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Models.World;

namespace StyleService.Services;

public sealed class NoirUrbanStyleProfileRegistry : IStyleProfileRegistry
{
    /// <summary>Stable preset id; opaque slug — not derived from any
    /// closed enum. Niche affinity points at the N20.2 string-keyed
    /// `"noir-urban"` niche.</summary>
    public const string NoirUrbanPresetId = "noir_urban_rain_alley_v1";

    private readonly StyleProfilePreset _noirUrban;
    private readonly Dictionary<string, StyleProfilePreset> _byId;

    public NoirUrbanStyleProfileRegistry()
    {
        var profile = new StyleProfile(
            Id: NoirUrbanPresetId,
            ArtStyle: "noir_cinematic",
            ColorPalette: "midnight_neon",
            LineStyle: "soft_silhouette",
            TextureStyle: "wet_specular",
            PromptSuffix:
                "noir cinematic, wet asphalt reflections, magenta and cyan neon spill, " +
                "long shadows, low-angle anamorphic framing, rain streaks",
            NegativePrompt:
                "bright daylight, pastel, cartoon flat, festival imagery, mythological iconography",
            ContentHash: "preset:" + NoirUrbanPresetId);

        _noirUrban = new StyleProfilePreset(
            Profile: profile,
            ReferencePaletteRgb: new[]
                { 0x0A0B10, 0x1A1F2E, 0xE1166A, 0x18A8C0, 0x4F4032, 0xF0E2D0 },
            SignatureTags: new[]
                { "noir", "rain-alley", "neon", "detective", "informant", "night-city" },
            NicheAffinity: new[]
                { "noir-urban" }, // string-keyed slug from N20.2 INicheRegistry surface
            MoodAffinity: new[]
                { "tense", "mysterious", "watchful" });

        _byId = new Dictionary<string, StyleProfilePreset>(System.StringComparer.OrdinalIgnoreCase)
        {
            [NoirUrbanPresetId] = _noirUrban,
        };
    }

    public IReadOnlyList<StyleProfilePreset> All => _byId.Values.ToArray();

    public StyleProfilePreset? ById(string id) =>
        id is not null && _byId.TryGetValue(id, out var p) ? p : null;
}
