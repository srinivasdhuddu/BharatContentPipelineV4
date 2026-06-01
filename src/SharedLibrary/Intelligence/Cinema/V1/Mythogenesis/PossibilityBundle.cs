// Bharat Cinema OS - Phase F. Possibility bundle receipt.
// Signed archive of N counterfactual tensor variants + their
// critique scores, with the best-variant pointer. Reason-trace
// cinema.myth.possibility.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Cinema.V1.Mythogenesis;

public sealed record PossibilityBundle(
    string Schema,
    string JobId,
    int VariantCount,
    int BestVariantIndex,
    double BestAggregateScore,
    bool BestVerdict,
    ImmutableArray<PossibilityVariant> Variants,
    string SourceRequestHashBlake2b,
    string SourceTensorHashBlake2b,
    string BestTensorHashBlake2b,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.myth.possibility.v1";
    public const int MinVariants = 2;
    public const int MaxVariants = 8;
}
