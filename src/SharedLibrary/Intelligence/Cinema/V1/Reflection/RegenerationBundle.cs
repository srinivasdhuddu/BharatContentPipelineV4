// Bharat Cinema OS - Phase E. Regeneration bundle receipt.
// Witness for the regen loop: final tensor + critique + audience +
// regen count + signed bundle hash. Reason-trace
// cinema.reflect.regen.

namespace SharedLibrary.Intelligence.Cinema.V1.Reflection;

public sealed record RegenerationBundle(
    string Schema,
    string JobId,
    int RegenerationCount,
    bool Converged,
    string FinalTensorHashBlake2b,
    string FinalCritiqueHashBlake2b,
    string FinalObservationHashBlake2b,
    string SourceRequestHashBlake2b,
    string CritiqueBundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.reflect.regen.v1";
    public const int MaxIterations = 3;
}
