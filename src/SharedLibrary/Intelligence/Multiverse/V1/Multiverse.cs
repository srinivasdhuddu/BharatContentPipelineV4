// RCOS-L7.5 (KAN-365) — Cinematic Multiverse Explorer types.
//
// Generate N branching variants (5..20) of a single beat, score each
// on three deterministic axes (emotion / pacing / balance), and
// commit to the optimal one as a signed selection bundle.
//
// Ns: cinema.rcos.multiverse
//
// Honest scope: variants are deterministic perturbations of an
// ErseProposalBundle child seed — i.e. they live BEHIND determinism
// (CIL #1). Scoring is pure-function, replay-equal, no clock.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Multiverse.V1;

public sealed record MultiverseVariant(
    int VariantIndex,
    string ChildSeedHashBlake2b,
    string BundleHashBlake2b,
    int EmotionScoreThousandths,
    int PacingScoreThousandths,
    int BalanceScoreThousandths,
    int AggregateScoreThousandths)
{
    public const string SchemaTag = "cinema.rcos.multiverse.variant.v1";
}

public sealed record MultiverseSelectionBundle(
    string Schema,
    string JobId,
    int BeatIndex,
    string ParentSeedHashBlake2b,
    int VariantCount,
    ImmutableArray<MultiverseVariant> Variants,
    int SelectedVariantIndex,
    string SelectedVariantBundleHashBlake2b,
    int SelectedAggregateScoreThousandths,
    string FrontierMerkleHashBlake2b,
    string ExploredAtUtcIso,
    string SelectionHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rcos.multiverse.selection.v1";

    /// <summary>Charter floor on the branching frontier (DoD: 5–20 variants).</summary>
    public const int MinVariantCount = 5;

    /// <summary>Charter ceiling on the branching frontier (DoD: 5–20 variants).</summary>
    public const int MaxVariantCount = 20;
}
