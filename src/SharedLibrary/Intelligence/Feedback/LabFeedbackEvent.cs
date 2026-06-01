// INTEL.4 — Video Lab feedback engine (gap 4).
// Captures every human edit in the lab + side-effects four ranking caches:
//   1. Scene templates       — re-weighted by edit count
//   2. Motion profiles       — discounted on motion-intensity edits
//   3. ML.NET training data   — appends DecisionTrainingExample rows
//   4. Asset ranking scores  — decremented per substitution

namespace SharedLibrary.Intelligence.Feedback;

/// <summary>
/// Locked taxonomy of human-actionable lab edits.  Adding a value is a
/// schema-version bump (see WIRE.4); the lint test asserts every value here
/// has a matching row in the feedback-engine routing table.
/// </summary>
public enum LabFeedbackKind
{
    SlowScene,           // user dragged scene-duration handle outward
    SpeedScene,          // user dragged scene-duration handle inward
    ChangeEmotion,       // emotion tag re-assigned
    ReplaceVoice,        // voice clip swapped (own voice / different voice)
    ReplaceAsset,        // background/character/prop swapped
    EditCaption,         // burned-in caption edited
    AdjustMotion,        // motion intensity slider moved
    PinRenderMode,       // user forced a specific RenderMode on the scene
    AddTransition,       // transition inserted between two scenes
    ApproveScene,        // explicit approval (positive feedback signal)
}

/// <summary>One captured edit.  Persisted to <c>intel.LabFeedbackEvents</c>.</summary>
public sealed record LabFeedbackEvent(
    Guid Id,
    Guid JobId,
    int? SceneNumber,
    LabFeedbackKind Kind,
    /// <summary>JSON payload of the edit's before/after (caller-defined shape per kind).</summary>
    string PayloadJson,
    DateTimeOffset CapturedAtUtc,
    /// <summary>Authn principal that authored the edit (oid claim or service id).</summary>
    string AuthorPrincipal);
