// Bharat Cinema OS · N2 sub-step N2.6 · RarFilmBundle (PCDU sibling).
//
// One parent node, N tier-master siblings. All five tier masters
// for one FilmId bind into a single signed audit record. The
// MastersJson is canonicalised by tier-rank (T720..T8K), so
// signature is determinism-preserving.
//
// Charter-Rule-13 surveillance (G-N2-12) is scoped to this record.

namespace SharedLibrary.Intelligence.Render.V1.Rarg;

public sealed record RarFilmBundle(
    string Schema,
    string FilmId,
    string ParentNodeId,
    string MastersJson,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.render.film.bundle.v1";
}
