namespace SharedLibrary.Enums;

/// <summary>
/// Status of a single pipeline stage within a language variant.
/// </summary>
public enum StageStatus
{
    /// <summary>Stage has not started yet.</summary>
    Pending = 0,
    
    /// <summary>Stage is currently being processed.</summary>
    Processing = 1,
    
    /// <summary>Stage completed successfully.</summary>
    Completed = 2,
    
    /// <summary>Stage failed and is not retrying.</summary>
    Failed = 3,
    
    /// <summary>Stage failed but is scheduled for retry.</summary>
    Retrying = 4,
    
    /// <summary>Stage was skipped (e.g., English doesn't need translation).</summary>
    Skipped = 5,
    
    /// <summary>Stage is waiting for user input/edit.</summary>
    AwaitingEdit = 6,
    
    /// <summary>Stage has warnings but can proceed.</summary>
    Warning = 7
}

/// <summary>
/// Pipeline stage identifiers for per-language tracking.
/// Existing IDs 0..5 are STABLE (serialized into DB). V3.1 stages are inserted at 10+
/// to avoid colliding with legacy rows.
/// </summary>
public enum PipelineStage
{
    // ── Legacy V1 stages (IDs frozen) ──
    Script      = 0,
    Translation = 1,
    Voice       = 2,
    Video       = 3,   // Shotstack slideshow — used for RenderMode.Slideshow
    Review      = 4,
    Upload      = 5,

    // ── V3.1 cinematic stages ──
    SceneIntelligence = 10,
    AssetFactory      = 11,
    Timeline          = 12,
    Render            = 13   // CinematicRenderService — cinematic modes only
}

/// <summary>
/// Review result from AI policy check.
/// </summary>
public enum ReviewResult
{
    /// <summary>Not yet reviewed.</summary>
    Pending = 0,
    
    /// <summary>All checks passed.</summary>
    Passed = 1,
    
    /// <summary>Has warnings but can proceed.</summary>
    Warning = 2,
    
    /// <summary>Has errors that must be fixed.</summary>
    Error = 3
}
