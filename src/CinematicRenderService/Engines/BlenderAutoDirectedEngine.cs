// RM.4 — BlenderAutoDirectedEngine: same as RM.3 but runs IRenderDirector
// first to pick (Archetype, Environment, CameraPreset, ProceduralIntensity)
// from the per-scene SceneIntel + locked CharacterIdentities.  The director's
// rationale string-list is preserved on the resulting BlenderJobSpec.

using System.Text.Json;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Identity;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Ml;
using SharedLibrary.RenderEngines;
using SharedLibrary.RenderEngines.Blender;

namespace CinematicRenderService.Engines;

/// <summary>
/// 3D auto-directed engine.  Inherits the submission path from
/// <see cref="BlenderParametricEngine"/>; overrides spec construction to
/// substitute director-picked presets.
/// </summary>
public sealed class BlenderAutoDirectedEngine : BlenderParametricEngine
{
    private readonly IRenderDirector _director;

    /// <summary>
    /// Engines are stateless; per-job inputs (scene intel + characters) are
    /// passed via <see cref="RenderPlan.RationaleJson"/>.  Shape:
    /// <c>{"scene":{...SceneIntel...},"characters":[{...}, ...]}</c>.
    /// When absent, falls back to the parametric default spec.
    /// </summary>
    public BlenderAutoDirectedEngine(
        IBlenderJobService blender,
        IRenderDirector director,
        ILogger<BlenderAutoDirectedEngine> log)
        : base(blender, BridgeLogger(log))
    {
        _director = director;
    }

    public override string EngineId => "blender-auto-directed-v1";
    public override RenderMode Mode => RenderMode.BlenderAutoDirected;

    protected override BlenderJobSpec BuildSpec(RenderPlan plan)
    {
        var inputs = ParseInputs(plan.RationaleJson);
        if (inputs is null)
        {
            // No director inputs supplied; degrade to the parametric default.
            // Caller still gets a working spec, just without ML-picked presets.
            return base.BuildSpec(plan);
        }

        var decision = _director.Direct(inputs.Scene, inputs.Characters);
        return new BlenderJobSpec(
            JobId: plan.JobId,
            SceneNumber: plan.SceneNumber,
            Mode: Mode,
            Archetype: decision.Archetype,
            Environment: decision.Environment,
            CameraPreset: decision.CameraPreset,
            RenderIrPath: plan.RenderIrPath,
            OutputMp4Path: plan.OutputMp4Path,
            ProceduralIntensity: decision.ProceduralIntensity,
            CostCeilingUsd: 5.00m);
    }

    /// <summary>Director-input envelope expected on <see cref="RenderPlan.RationaleJson"/>.</summary>
    public sealed record AutoDirectedInputs(SceneIntel Scene, IReadOnlyList<CharacterIdentity> Characters);

    internal static AutoDirectedInputs? ParseInputs(string? rationaleJson)
    {
        if (string.IsNullOrWhiteSpace(rationaleJson)) return null;
        try
        {
            return JsonSerializer.Deserialize<AutoDirectedInputs>(rationaleJson, JsonOpts);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        IncludeFields = true,
    };

    // The base class needs an ILogger<BlenderParametricEngine>; the DI container
    // gives us an ILogger<BlenderAutoDirectedEngine>.  Bridge by category-rename.
    private static ILogger<BlenderParametricEngine> BridgeLogger(ILogger<BlenderAutoDirectedEngine> inner)
        => new BridgedLogger(inner);

    private sealed class BridgedLogger(ILogger<BlenderAutoDirectedEngine> inner) : ILogger<BlenderParametricEngine>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => inner.BeginScope(state);
        public bool IsEnabled(LogLevel logLevel) => inner.IsEnabled(logLevel);
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => inner.Log(logLevel, eventId, state, exception, formatter);
    }
}
