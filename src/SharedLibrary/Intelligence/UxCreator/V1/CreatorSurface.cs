// Bharat Cinema OS · E29 — Addictive Creator Surface.
// Story DSL bar + live taste thumbnails + pressure-tensor glow
// on scene graph + pull-to-regenerate beat — every cognitive layer
// surfaced as a signed interactive timeline.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.UxCreator.V1;

public sealed record CreatorTimelineMoment(
    string Schema,
    int MomentIndex,
    long MomentAtMicros,
    string DslBarTextHashBlake2b,
    string TasteProposalThumbsHashBlake2b,
    string PressureTensorHashBlake2b,
    string SceneGraphHashBlake2b,
    bool PullToRegenerateInvoked,
    string MomentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ux.creator.moment.v1";
}

public sealed record CreatorSurfaceTimeline(
    string Schema,
    string SessionId,
    string CreatorId,
    ImmutableArray<CreatorTimelineMoment> Moments,
    string TimelineMerkleHashBlake2b,
    string TimelineHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ux.creator.timeline.v1";
}
