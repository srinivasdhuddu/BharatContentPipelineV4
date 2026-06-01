// Bharat Cinema OS · N2 sub-step N2.4 · EncodedMaster record.
//
// Per-tier render-output descriptor. Bound to the BPF intermediate
// (one BPF, N masters) and to the FilmId (per-FilmId PCDU lineage).
// MasterHashBlake2b is the canonical content hash; SignatureHex is
// the textbook-RSA signature over the canonical JSON minus the
// hash + signature fields.
//
// N.B. FrameCount is a render attribute (legitimate). The
// Charter-Rule-13 surveillance gate (G-N2-12) is scoped to audit
// records (RarFilmBundle), not to render-output descriptors.

namespace SharedLibrary.Intelligence.Render.V1.Rarg;

public sealed record EncodedMaster(
    string Schema,
    string Tier,
    int    Width,
    int    Height,
    int    FrameRate,
    int    FrameCount,
    string BpfIntermediateHashBlake2b,
    string FilmId,
    string MasterHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.render.master.v1";
}
