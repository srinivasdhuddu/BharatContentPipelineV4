// Bharat Cinema OS · E22 — End-to-End Provenance Chain.
// Every frame's lineage merkle-chained and signed:
// source-asset → motif → render-kernel → mux → publish.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Prov.V1;

public sealed record ProvenanceLink(
    string Schema,
    int LinkIndex,
    string StageTag,
    string PayloadHashBlake2b,
    string PreviousLinkHashBlake2b,
    string LinkHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.prov.link.v1";
}

public sealed record ProvenanceChainReceipt(
    string Schema,
    string JobId,
    ImmutableArray<ProvenanceLink> Links,
    string MerkleRootBlake2b,
    string ChainHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.prov.chain.v1";
}
