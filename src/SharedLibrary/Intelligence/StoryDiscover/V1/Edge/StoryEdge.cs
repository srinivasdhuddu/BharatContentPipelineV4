// Bharat Cinema OS · E16.D2 — Story edge v1.

namespace SharedLibrary.Intelligence.StoryDiscover.V1.Edge;

public sealed record StoryEdge(
    string Schema,
    string FromNodeId,
    string ToNodeId,
    string KindTag,
    long WeightMicro,
    string EdgeHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.story.discover.edge.v1";
}
