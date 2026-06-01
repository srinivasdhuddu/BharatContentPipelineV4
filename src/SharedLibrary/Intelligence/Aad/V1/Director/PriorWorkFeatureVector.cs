// Bharat Cinema OS · N5 sub-step N5.2 · PriorWorkFeatureVector.
//
// Signed aggregated feature vector over the PCDU prior-film
// library. AIM §14. The aggregated body is an opaque CSV at the
// contract layer; the real extractor walks PCDU later.
//
// Schema tag: cinema.aad.prior.v1
// Ns:         cinema.aad.prior

namespace SharedLibrary.Intelligence.Aad.V1.Director;

public sealed record PriorWorkFeatureVector(
    string Schema,
    int    FilmCount,
    string AggregatedFeatureCsv,
    string PriorFeatureHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.aad.prior.v1";
}
