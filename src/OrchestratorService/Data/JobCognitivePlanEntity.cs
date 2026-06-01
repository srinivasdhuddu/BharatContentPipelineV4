// VL.cog.feedback — Innovation 4.1: EF row for the Replay Vault.
//
// Mirrors JobCognitivePlanSnapshot 1:1. EnginesPlanned stored as JSON via
// PipelineDbContext value-converter. Primary key = JobId (UPSERT pattern).

using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;

namespace OrchestratorService.Data;

public sealed class JobCognitivePlanEntity
{
    public Guid JobId { get; set; }
    public string ScriptHash { get; set; } = string.Empty;
    public UserRenderIntent Intent { get; set; }
    public long PredictedEtaP50Ms { get; set; }
    public int TotalSceneCount { get; set; }
    public int BlenderSceneCount { get; set; }
    public int AsyncWorkerSceneCount { get; set; }
    public int FallbackSceneCount { get; set; }
    public int TotalAssetSlots { get; set; }
    public int ReuseCount { get; set; }
    public int RegenerateCount { get; set; }
    public List<string> EnginesPlanned { get; set; } = new();
    public DateTimeOffset PlannedAtUtc { get; set; }
    public string Fingerprint { get; set; } = string.Empty;

    public JobCognitivePlanSnapshot ToSnapshot() =>
        new(
            JobId:                 JobId,
            ScriptHash:            ScriptHash,
            Intent:                Intent,
            PredictedEtaP50Ms:     PredictedEtaP50Ms,
            TotalSceneCount:       TotalSceneCount,
            BlenderSceneCount:     BlenderSceneCount,
            AsyncWorkerSceneCount: AsyncWorkerSceneCount,
            FallbackSceneCount:    FallbackSceneCount,
            TotalAssetSlots:       TotalAssetSlots,
            ReuseCount:            ReuseCount,
            RegenerateCount:       RegenerateCount,
            EnginesPlanned:        EnginesPlanned.ToArray(),
            PlannedAtUtc:          PlannedAtUtc,
            Fingerprint:           Fingerprint ?? string.Empty);

    public static JobCognitivePlanEntity FromSnapshot(JobCognitivePlanSnapshot s) =>
        new()
        {
            JobId                 = s.JobId,
            ScriptHash            = s.ScriptHash,
            Intent                = s.Intent,
            PredictedEtaP50Ms     = s.PredictedEtaP50Ms,
            TotalSceneCount       = s.TotalSceneCount,
            BlenderSceneCount     = s.BlenderSceneCount,
            AsyncWorkerSceneCount = s.AsyncWorkerSceneCount,
            FallbackSceneCount    = s.FallbackSceneCount,
            TotalAssetSlots       = s.TotalAssetSlots,
            ReuseCount            = s.ReuseCount,
            RegenerateCount       = s.RegenerateCount,
            EnginesPlanned        = new List<string>(s.EnginesPlanned ?? Array.Empty<string>()),
            PlannedAtUtc          = s.PlannedAtUtc,
            Fingerprint           = s.Fingerprint ?? string.Empty,
        };
}
