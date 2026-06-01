// Bharat Cinema OS - Phase PCDU-1 - PcduNode.
//
// The atomic citizen of the Persistent Content-addressed Diegetic
// Universe (PCDU). Every cinema artefact lives in the universe as
// exactly one signed PcduNode. Nodes form a Merkle DAG via
// ParentIds; the universe is content-addressed (NodeId = Blake2b-
// 256 over canonical-JSON of node-with-NodeId-and-SignatureHex
// blanked) and append-only on disk (see PcduStore in PCDU-2).
//
// Schema tag: rcos.pcdu.node.v1.
//
// Determinism contract:
//   - All ParentIds are sorted Ordinal-ascending before signing.
//   - PayloadCanonical is opaque-but-canonical JSON minted by
//     the producing engine (E1..E7). Any non-canonical payload
//     will break Replay; that is intentional.
//   - Reason starts with "rcos.pcdu.node|".
//
// Vow 8 honesty: this record proves NodeId integrity + signature
// over the payload. It does NOT validate domain-correctness of
// the payload (that is the job of the kind-specific schema
// landed alongside each engine).

namespace SharedLibrary.Intelligence.Pcdu.V1;

using System.Collections.Immutable;

public sealed record PcduNode(
    string Schema,
    PcduKind Kind,
    ImmutableArray<string> ParentIds,
    string PayloadCanonical,
    string Reason,
    string NodeId,
    string SignatureHex)
{
    public const string SchemaTag = "rcos.pcdu.node.v1";
}
