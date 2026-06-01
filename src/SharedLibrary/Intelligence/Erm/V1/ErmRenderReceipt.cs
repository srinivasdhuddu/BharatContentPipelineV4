// Bharat Cinema OS · E41 — Emotional Render Modes (ERM).

namespace SharedLibrary.Intelligence.Erm.V1;

/// <summary>
/// Signed ERM receipt: renderer biases derived from ENS tensor.
/// Re-render determinism guaranteed by re-deriving from the same
/// source tensor hash.
/// </summary>
public sealed record ErmRenderReceipt(
    string Schema,
    string BeatId,
    string StoryAxisTag,
    string NativityAxisTag,
    double LightingDiffusion,
    double ShadowStability,
    double ColorBreathing,
    double DepthFalloff,
    string SourceTensorHashBlake2b,
    string RenderHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.erm.render.v1";
}
