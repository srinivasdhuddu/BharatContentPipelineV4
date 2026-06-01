using System;
using System.Collections.Generic;

namespace SharedLibrary.Contracts;

/// <summary>
/// INNOVATION-LOCK Phase 1.2 — canonical job contract carried across every
/// service in the pipeline. Every cross-service call MUST forward this
/// envelope so determinism, reasoning, and provenance can be reconstructed
/// from a single recipe.json at the end.
/// </summary>
public sealed record JobContract(
    string JobId,
    long MasterSeed,
    JobMode Mode,
    string Topic,
    string PrimaryLanguage,
    IReadOnlyList<string> AdditionalLanguages,
    int DurationSeconds,
    string KernelVersion,
    DateTime CreatedUtc);

public enum JobMode
{
    Slideshow = 1,
    TwoPointFiveD = 2,
    ThreeD = 3,
    Hybrid3DPlus2_5D = 4
}

/// <summary>
/// Per-stage execution envelope. Stage-level seed is derived from the job's
/// master seed via SeedService.DeriveStage.
/// </summary>
public sealed record StageEnvelope(
    string JobId,
    string StageId,
    string StageName,
    int StageSeed,
    string KernelTraceId,
    DateTime StartedUtc);

/// <summary>
/// A single reason emitted by a primitive call inside a stage. Aggregated
/// into recipe.json.reasons[] at the end of the job.
/// </summary>
public sealed record ReasonTrace(
    string JobId,
    string StageId,
    string Namespace,
    string Reason,
    DateTime Utc);
