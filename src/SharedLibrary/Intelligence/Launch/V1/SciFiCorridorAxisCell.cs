// Bharat Cinema OS · N23 Wave N23.2 — SciFiCorridor axis-cell tenant.
//
// Third concrete `AxisCell` triple, pushing the U.2 seam from N=2
// to N=3. Domain is neither Hindu/Indian nor noir-detective —
// proves the U.2 carrier accepts arbitrary triples regardless of
// story-domain.
//
// Ns: cinema.launch.axis-cell.scifi-corridor

namespace SharedLibrary.Intelligence.Launch.V1;

/// <summary>
/// Third tenant for the U.2 `AxisCell` seam — a sci-fi corridor
/// breach vignette triple. Aligns with the matching N23 niche-registry,
/// seed factory, composer id, and nativity-vocab slug.
/// </summary>
public static class SciFiCorridorAxisCell
{
    /// <summary>Story-axis tag — matches the N23.2 niche-registry
    /// default and the N23.3 composer id stem.</summary>
    public const string StoryAxisTag = "T14-scifi-corridor-breach";

    /// <summary>Nativity-axis tag — neutral English corridor.</summary>
    public const string NativityAxisTag = "N14-neutral-corridor-english";

    /// <summary>Format-axis tag — universal F1 runtime cinema.</summary>
    public const string FormatAxisTag = "F1-full-3d-runtime-cinema";

    /// <summary>Pre-constructed cell — convenient at composition root.</summary>
    public static readonly AxisCell Value =
        new(StoryAxisTag, NativityAxisTag, FormatAxisTag);
}
