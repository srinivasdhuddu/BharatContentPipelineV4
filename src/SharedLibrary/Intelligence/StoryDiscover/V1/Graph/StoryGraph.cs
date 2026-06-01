// Bharat Cinema OS · E16.D3 — Story graph v1.

using System.Collections.Immutable;
using SharedLibrary.Intelligence.StoryDiscover.V1.Edge;
using SharedLibrary.Intelligence.StoryDiscover.V1.Node;

namespace SharedLibrary.Intelligence.StoryDiscover.V1.Graph;

public sealed record StoryGraph(
    string Schema,
    ImmutableArray<StoryNode> Nodes,
    ImmutableArray<StoryEdge> Edges,
    string GraphHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.story.discover.graph.v1";
}
