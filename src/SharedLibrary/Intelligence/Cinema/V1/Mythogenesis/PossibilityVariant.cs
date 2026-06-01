// Bharat Cinema OS - Phase F. Possibility variant record.
// One signed variant entry in the PossibilityBundle. Reason-trace
// cinema.myth.possibility.

namespace SharedLibrary.Intelligence.Cinema.V1.Mythogenesis;

public sealed record PossibilityVariant(
    int VariantIndex,
    string TensorHashBlake2b,
    string CritiqueHashBlake2b,
    double AggregateScore,
    bool Verdict);
