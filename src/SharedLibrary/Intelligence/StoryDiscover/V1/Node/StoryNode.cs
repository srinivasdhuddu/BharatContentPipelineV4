// Bharat Cinema OS · E16.D1 — Story node v1.

namespace SharedLibrary.Intelligence.StoryDiscover.V1.Node;

public sealed record StoryNode(
    string Schema,
    string NodeId,
    string EntityRef,
    string ActTag,
    long MoodMicro,
    string NodeHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.story.discover.node.v1";
}
