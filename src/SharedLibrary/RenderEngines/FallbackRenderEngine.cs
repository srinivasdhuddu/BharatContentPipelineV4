// STAGE.4 — Gap D: engine fallback chain.
// Decorator over IRenderEngine that tries primary → fallbacks in order.
// Records each fallback as a LabFeedbackEvent so ML Head 1 learns from it.

using Microsoft.Extensions.Logging;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Feedback;

namespace SharedLibrary.RenderEngines;

/// <summary>
/// Wraps an ordered list of engines.  Tries the primary; on failure, falls
/// back to the next engine, and so on.  Throws only if every engine fails.
/// Each fallback emits a <see cref="LabFeedbackKind.PinRenderMode"/> event
/// (with negative connotation in payload) so ML Head 1 down-weights the
/// failing mode for similar scenes.
/// </summary>
public sealed class FallbackRenderEngine : IRenderEngine
{
    private readonly IReadOnlyList<IRenderEngine> _chain;
    private readonly IVideoLabFeedbackEngine? _feedback;
    private readonly ILogger<FallbackRenderEngine>? _logger;

    public FallbackRenderEngine(
        IReadOnlyList<IRenderEngine> chain,
        IVideoLabFeedbackEngine? feedback = null,
        ILogger<FallbackRenderEngine>? logger = null)
    {
        if (chain is null || chain.Count == 0)
            throw new ArgumentException("Fallback chain must contain at least one engine.", nameof(chain));
        _chain = chain;
        _feedback = feedback;
        _logger = logger;
    }

    public string EngineId => $"fallback[{string.Join(">", _chain.Select(e => e.EngineId))}]";
    public RenderMode Mode => _chain[0].Mode;
    public RenderEngineCapabilities Capabilities => _chain[0].Capabilities;

    public Task<RenderEstimate> EstimateAsync(RenderPlan plan, CancellationToken ct)
        => _chain[0].EstimateAsync(plan, ct);

    public async Task<RenderResult> RenderAsync(RenderPlan plan, CancellationToken ct)
    {
        Exception? lastError = null;
        for (int i = 0; i < _chain.Count; i++)
        {
            var engine = _chain[i];
            try
            {
                _logger?.LogDebug("Render attempt {Attempt}/{Total} via {Engine}", i + 1, _chain.Count, engine.EngineId);
                return await engine.RenderAsync(plan with { Mode = engine.Mode }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                lastError = ex;
                _logger?.LogWarning(ex, "Engine {Engine} failed; falling back.", engine.EngineId);
                EmitFailureFeedback(plan, engine.Mode, ex);
            }
        }
        throw new InvalidOperationException(
            $"All {_chain.Count} engines failed for job {plan.JobId}.", lastError);
    }

    private void EmitFailureFeedback(RenderPlan plan, RenderMode failedMode, Exception ex)
    {
        if (_feedback is null) return;
        try
        {
            var ev = new LabFeedbackEvent(
                Id: Guid.NewGuid(),
                JobId: plan.JobId,
                SceneNumber: plan.SceneNumber,
                Kind: LabFeedbackKind.PinRenderMode,
                PayloadJson: $$"""{"failedMode":"{{failedMode}}","reason":"{{ex.GetType().Name}}","negative":true}""",
                CapturedAtUtc: DateTimeOffset.UtcNow,
                AuthorPrincipal: "system:fallback-render-engine");
            _feedback.CaptureAsync(ev, default).GetAwaiter().GetResult();
        }
        catch
        {
            // Feedback is best-effort; never let it block render fallback.
        }
    }
}
