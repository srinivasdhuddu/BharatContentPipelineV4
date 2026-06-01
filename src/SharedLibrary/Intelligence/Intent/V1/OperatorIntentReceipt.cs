// Bharat Cinema OS · E48 — OperatorIntent.
// Signed contract the new client UX sends to the engine. Engine refuses
// to run without a verifiable OperatorIntentReceipt (Master Plan v2 §11.3).

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Intent.V1;

/// <summary>
/// One signed operator intent. The new client UX produces this; the
/// engine refuses to begin work without a verified instance.
/// </summary>
public sealed record OperatorIntentReceipt(
    string Schema,
    string IntentId,
    string OperatorId,
    string StoryAxisTag,
    string NativityAxisTag,
    PerformanceModeTag PerformanceMode,
    string TargetEmbodimentId,
    int TargetDurationSeconds,
    int TargetFramesPerSecond,
    string CreatedAtUtc,
    string IntentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.intent.operator.v1";
}

/// <summary>
/// Declares whether the operator is asking for an intentional slideshow
/// output or a real cinematic performance. Mirrors PerformanceContractTag
/// (E33) at the operator boundary.
/// </summary>
public enum PerformanceModeTag
{
    Slideshow = 0,
    RealPerformance = 1,
}
