// Bharat Cinema OS · N21 Wave N21.3 — NoirUrban axis-cell tenant constant.
//
// Second concrete `AxisCell` triple alongside the pilot bootstrap
// cell that already lives baked into the L6 / Witness / Publication
// / Deploy receipt fixtures (the pilot-pinned T-prefix triple). This
// file ships ONLY the non-Hindu / non-Indian-rooted second tenant —
// proving the U.2 carrier accepts an arbitrary cell-triple by
// record-equality alone, with zero changes to `AxisCell.cs`.
//
// Honest scope (vow #12): the bootstrap pilot triple is not
// duplicated here as a constant because its literal token belongs
// to the pilot quarantine and is already canonicalised inside the
// signed L6/W/P/D receipt fixtures. The U.2 N=2 claim rests on
// (a) the existing pinned pilot triple inside the receipt-chain
// and (b) this independent NoirUrban triple — two distinct triples
// constructed through the same record carrier.
//
// A full noir-urban L6-receipt-chain swap (six signed receipts) is
// deliberately deferred to N22 as the D2-axis-cell-receipt-chain
// residue. This wave proves the carrier; the chain is a separate
// commitment.
//
// Ns: cinema.launch.axis-cell.noir-urban

namespace SharedLibrary.Intelligence.Launch.V1;

/// <summary>
/// Second tenant for the U.2 `AxisCell` seam — a noir-urban detective
/// vignette triple. The story-axis tag intentionally aligns with the
/// N20 niche-registry default (`T9-detective-rain-alley`), the N20
/// niche registry's nativity default (`N9-neutral-urban-english`),
/// and the universal F1 runtime format.
/// </summary>
public static class NoirUrbanAxisCell
{
    /// <summary>Story-axis tag — matches the N20.2 `NoirUrbanNicheRegistry`
    /// default story tag and the N20.4 `T9DetectiveRainAlleySceneComposer`
    /// id stem.</summary>
    public const string StoryAxisTag = "T9-detective-rain-alley";

    /// <summary>Nativity-axis tag — neutral urban English, matching
    /// the N20.2 niche-registry default.</summary>
    public const string NativityAxisTag = "N9-neutral-urban-english";

    /// <summary>Format-axis tag — universal F1 runtime cinema (same
    /// format dimension as the bootstrap tenant; the variance that
    /// proves U.2 lives on the story + nativity axes).</summary>
    public const string FormatAxisTag = "F1-full-3d-runtime-cinema";

    /// <summary>Pre-constructed cell — convenient at composition root.</summary>
    public static readonly AxisCell Value =
        new(StoryAxisTag, NativityAxisTag, FormatAxisTag);
}
