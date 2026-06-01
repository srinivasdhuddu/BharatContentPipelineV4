// Bharat Cinema OS · E34 — Emergent Narrative System (ENS).
// Signed deterministic narrative beat graph. Replaces ad-hoc story
// scaffolding with a verifiable receipt (Master Plan v2 §11.4).

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Ens.V1;

/// <summary>
/// One narrative beat (node) in the emergent narrative graph.
/// </summary>
public sealed record EnsBeat(
    string BeatId,
    string BeatKind,
    string StoryAxisTag,
    string NativityAxisTag,
    string PayloadHashBlake2b);

/// <summary>
/// Directed edge between two narrative beats with a typed relation.
/// </summary>
public sealed record EnsEdge(
    string FromBeatId,
    string ToBeatId,
    string RelationKind);

/// <summary>
/// Signed receipt of the deterministic narrative beat graph for a shot.
/// </summary>
public sealed record EnsGraphReceipt(
    string Schema,
    string GraphId,
    string StoryAxisTag,
    string NativityAxisTag,
    int BeatCount,
    int EdgeCount,
    string BeatsMerkleHashBlake2b,
    string EdgesMerkleHashBlake2b,
    string GraphHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ens.graph.v1";
}
