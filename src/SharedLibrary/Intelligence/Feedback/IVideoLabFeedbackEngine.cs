using SharedLibrary.Intelligence.Decisions;

namespace SharedLibrary.Intelligence.Feedback;

/// <summary>
/// INTEL.4 — feedback engine.  Concrete persistence-backed impl lives at
/// VL.x; <see cref="InMemoryFeedbackEngine"/> services HARNESS S07_Adaptive
/// + the dummy seed.
/// </summary>
public interface IVideoLabFeedbackEngine
{
    /// <summary>Captures an edit + emits one <see cref="DecisionTrainingExample"/> row.</summary>
    Task<DecisionTrainingExample?> CaptureAsync(LabFeedbackEvent ev, CancellationToken ct = default);

    /// <summary>Snapshot of every captured event (test/seed inspection).</summary>
    IReadOnlyList<LabFeedbackEvent> Events { get; }

    /// <summary>Snapshot of every emitted training example (test/seed inspection).</summary>
    IReadOnlyList<DecisionTrainingExample> EmittedTrainingExamples { get; }
}

/// <summary>Single-process, thread-safe in-memory engine.  Does NOT persist.</summary>
public sealed class InMemoryFeedbackEngine : IVideoLabFeedbackEngine
{
    private readonly List<LabFeedbackEvent> _events = new();
    private readonly List<DecisionTrainingExample> _emitted = new();
    private readonly object _gate = new();

    public IReadOnlyList<LabFeedbackEvent> Events
    {
        get { lock (_gate) return _events.ToArray(); }
    }

    public IReadOnlyList<DecisionTrainingExample> EmittedTrainingExamples
    {
        get { lock (_gate) return _emitted.ToArray(); }
    }

    public Task<DecisionTrainingExample?> CaptureAsync(LabFeedbackEvent ev, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(ev);

        var routed = Route(ev);
        lock (_gate)
        {
            _events.Add(ev);
            if (routed is not null) _emitted.Add(routed);
        }
        return Task.FromResult(routed);
    }

    /// <summary>
    /// Routes the edit to the matching ML head's training table.  Locked:
    /// every value in <see cref="LabFeedbackKind"/> has a row here, asserted
    /// by INTEL.9 lint.
    /// </summary>
    private static DecisionTrainingExample? Route(LabFeedbackEvent ev)
    {
        // Map: feedback-kind → which decision head learns from it + what label.
        // Label semantics: classifier heads use class index; scorer heads use scalar.
        return ev.Kind switch
        {
            // Render-mode classifier learns from explicit pins (label = chosen class).
            LabFeedbackKind.PinRenderMode => Make(DecisionHead.RenderModeClassifier, ev,
                features: new[] { 0.5f, 0.5f, 0.5f, 1.0f, 4f, 2f },
                label: ExtractRenderModeClass(ev.PayloadJson)),

            // Asset-reuse predictor learns from substitutions (negative label).
            LabFeedbackKind.ReplaceAsset => Make(DecisionHead.AssetReusePredictor, ev,
                features: new[] { 0.4f, 30f, 1f, 0f, 0f }, label: 0f),

            // Scene-complexity scorer learns from speed/slow edits (label = relative duration delta).
            LabFeedbackKind.SlowScene  => Make(DecisionHead.SceneComplexityScorer, ev,
                features: new[] { 100f, 4f, 2f, 0.5f, 5f }, label: 0.75f),
            LabFeedbackKind.SpeedScene => Make(DecisionHead.SceneComplexityScorer, ev,
                features: new[] { 100f, 4f, 2f, 0.5f, 5f }, label: 0.35f),

            // Retention predictor learns from approvals (positive feedback).
            LabFeedbackKind.ApproveScene => Make(DecisionHead.RetentionPredictor, ev,
                features: new[] { 180f, 0.6f, 1f, 5f, 0f }, label: 0.78f),

            // Emotion / voice / caption / motion / transition edits are captured
            // for downstream auditing but don't currently feed an ML head.
            _ => null,
        };
    }

    private static DecisionTrainingExample Make(DecisionHead head, LabFeedbackEvent ev, float[] features, float label)
        => new(Guid.NewGuid(), head, ev.JobId, ev.SceneNumber, features, label, DateTimeOffset.UtcNow,
               $"lab-feedback:{ev.Kind}");

    private static float ExtractRenderModeClass(string payloadJson)
    {
        // Cheap parse: payload contains "mode":"<RenderMode>" — map to class index.
        if (string.IsNullOrEmpty(payloadJson)) return 1f; // default Parallax2_5D
        if (payloadJson.Contains("Slideshow", StringComparison.OrdinalIgnoreCase))            return 0f;
        if (payloadJson.Contains("Parallax2_5D", StringComparison.OrdinalIgnoreCase))        return 1f;
        if (payloadJson.Contains("BlenderParametric", StringComparison.OrdinalIgnoreCase))    return 2f;
        if (payloadJson.Contains("BlenderAutoDirected", StringComparison.OrdinalIgnoreCase))  return 3f;
        return 1f;
    }
}
