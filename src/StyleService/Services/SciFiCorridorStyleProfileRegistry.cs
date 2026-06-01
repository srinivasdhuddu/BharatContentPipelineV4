// Bharat Cinema OS · N23 Wave N23.2 — SciFiCorridor style-profile registry tenant.
//
// Third concrete `IStyleProfileRegistry` tenant alongside the
// bootstrap and noir-urban registries — pushes the U.5 seam from
// N=2 to N=3. One preset whose `NicheAffinity` references the
// N23.2 string-keyed `"scifi-corridor"` slug, proving the U.5 seam
// accepts a sci-fi industrial style preset with zero edits to
// substrate, bootstrap, or `AddBharatStyleSeams()`.
//
// Ns: cinema.style.profile.scifi-corridor

using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Models.World;

namespace StyleService.Services;

public sealed class SciFiCorridorStyleProfileRegistry : IStyleProfileRegistry
{
    public const string SciFiCorridorPresetId = "scifi_corridor_breach_v1";

    private readonly StyleProfilePreset _scifi;
    private readonly Dictionary<string, StyleProfilePreset> _byId;

    public SciFiCorridorStyleProfileRegistry()
    {
        var profile = new StyleProfile(
            Id: SciFiCorridorPresetId,
            ArtStyle: "scifi_industrial",
            ColorPalette: "cyan_amber_warning",
            LineStyle: "hard_panel",
            TextureStyle: "brushed_metal",
            PromptSuffix:
                "sci-fi industrial corridor, cyan holographic console light, " +
                "amber emergency strobes pulsing, ventilation steam plume, " +
                "blast-door panel detail, low-angle 28mm framing, hazard signage",
            NegativePrompt:
                "warm daylight, pastoral landscape, hand-painted, festival imagery, " +
                "mythological iconography, rain-slick noir alley, soft silhouette",
            ContentHash: "preset:" + SciFiCorridorPresetId);

        _scifi = new StyleProfilePreset(
            Profile: profile,
            ReferencePaletteRgb: new[]
                { 0x0A0E12, 0x1C2530, 0x18D8E8, 0xFFB020, 0x707880, 0xE8F0F8 },
            SignatureTags: new[]
                { "scifi", "corridor", "blast-door", "engineer", "drone", "hazard-amber" },
            NicheAffinity: new[]
                { "scifi-corridor" }, // string-keyed slug from N23.2 SciFiCorridorNicheRegistry
            MoodAffinity: new[]
                { "urgent", "industrial", "alert" });

        _byId = new Dictionary<string, StyleProfilePreset>(System.StringComparer.OrdinalIgnoreCase)
        {
            [SciFiCorridorPresetId] = _scifi,
        };
    }

    public IReadOnlyList<StyleProfilePreset> All => _byId.Values.ToArray();

    public StyleProfilePreset? ById(string id) =>
        id is not null && _byId.TryGetValue(id, out var p) ? p : null;
}
