// RM.3/RM.4 — Blender job submission contract.
// Lives in SharedLibrary so any service can produce/consume jobs.  Concrete
// RabbitMQ-backed impl lands at BL.x; until then, NotWiredBlenderJobService
// is the registered default and throws with a pointer to the BL milestone.

using SharedLibrary.Enums;

namespace SharedLibrary.RenderEngines.Blender;

/// <summary>Locked archetype tags the director picks from.</summary>
public static class BlenderArchetypes
{
    public const string DivineWarrior   = "divine-warrior";    // Krishna/Arjuna combat scenes // QUARANTINE-PILOT: FirstMovie pilot reference (U.3)
    public const string Sage            = "sage";              // teaching scenes
    public const string Devotee         = "devotee";           // worship scenes
    public const string CommonPerson    = "common-person";     // crowd / villager
}

/// <summary>Locked environment tags.</summary>
public static class BlenderEnvironments
{
    public const string Battlefield  = "battlefield-kurukshetra"; // QUARANTINE-PILOT: FirstMovie pilot reference (U.3)
    public const string Forest       = "forest-ashram";
    public const string Palace       = "palace-court";
    public const string Studio       = "studio-neutral";       // last-resort fallback
}

/// <summary>Locked camera presets.</summary>
public static class BlenderCameraPresets
{
    public const string ShoulderTrack = "shoulder-track";   // 35mm-equiv, follows subject
    public const string OrbitWide     = "orbit-wide";       // 24mm-equiv, slow orbit
    public const string LockedClose   = "locked-close";     // 85mm-equiv, static portrait
    public const string Crane         = "crane";            // sweeping wide-to-detail
}

/// <summary>Submitted by RenderEngines, executed by BL.x worker.</summary>
public sealed record BlenderJobSpec(
    Guid JobId,
    int? SceneNumber,
    RenderMode Mode,                        // BlenderParametric | BlenderAutoDirected
    string Archetype,                       // one of BlenderArchetypes
    string Environment,                     // one of BlenderEnvironments
    string CameraPreset,                    // one of BlenderCameraPresets
    string RenderIrPath,
    string OutputMp4Path,
    /// <summary>0..1 — how aggressively to use procedural fill (auto-directed leans high).</summary>
    float ProceduralIntensity,
    /// <summary>Hard ceiling; worker MUST short-circuit if exceeded.</summary>
    decimal CostCeilingUsd);

/// <summary>Result reported back when the job finishes.</summary>
public sealed record BlenderJobCompleted(
    Guid JobId,
    int? SceneNumber,
    string OutputMp4Path,
    TimeSpan ActualDuration,
    decimal ActualCostUsd,
    bool Succeeded,
    string? ErrorMessage);

/// <summary>Async job-submission boundary.  Concrete impl at BL.x posts onto RabbitMQ.</summary>
public interface IBlenderJobService
{
    Task<BlenderJobCompleted> SubmitAsync(BlenderJobSpec spec, CancellationToken ct);
}

/// <summary>
/// Default registration until BL.x ships.  Throws on submit with an actionable
/// message; pre-flight checks (e.g. IRenderEngine.EstimateAsync) still work.
/// </summary>
public sealed class NotWiredBlenderJobService : IBlenderJobService
{
    public Task<BlenderJobCompleted> SubmitAsync(BlenderJobSpec spec, CancellationToken ct)
        => throw new NotSupportedException(
            "IBlenderJobService is not wired yet — BL.x ships the RabbitMQ-backed worker. " +
            $"Job {spec.JobId} scene {spec.SceneNumber} requested mode {spec.Mode}. " +
            "Until BL.x lands, use RenderMode.Parallax2_5D or RenderMode.Slideshow, " +
            "or override the registered IBlenderJobService with a test stub.");
}
