// VL.cog.fingerprint — Innovation 4.2: EF row for the Cinematic DNA cache.
//
// Mirrors RenderOutputCacheEntry 1:1. Primary key = Fingerprint (UPSERT
// pattern). One row per unique creative-DNA fingerprint.

using System;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;

namespace OrchestratorService.Data;

public sealed class RenderOutputCacheEntity
{
    public string Fingerprint { get; set; } = string.Empty;
    public Guid SourceJobId { get; set; }
    public string ScriptHash { get; set; } = string.Empty;
    public UserRenderIntent Intent { get; set; }
    public RenderMode DominantMode { get; set; }
    public int TotalSceneCount { get; set; }
    public long ActualWallTimeMs { get; set; }
    public DateTimeOffset CompletedAtUtc { get; set; }
    public int HitCount { get; set; }

    public RenderOutputCacheEntry ToEntry() =>
        new(
            Fingerprint:      Fingerprint,
            SourceJobId:      SourceJobId,
            ScriptHash:       ScriptHash,
            Intent:           Intent,
            DominantMode:     DominantMode,
            TotalSceneCount:  TotalSceneCount,
            ActualWallTimeMs: ActualWallTimeMs,
            CompletedAtUtc:   CompletedAtUtc,
            HitCount:         HitCount);

    public static RenderOutputCacheEntity FromEntry(RenderOutputCacheEntry e) =>
        new()
        {
            Fingerprint      = e.Fingerprint,
            SourceJobId      = e.SourceJobId,
            ScriptHash       = e.ScriptHash,
            Intent           = e.Intent,
            DominantMode     = e.DominantMode,
            TotalSceneCount  = e.TotalSceneCount,
            ActualWallTimeMs = e.ActualWallTimeMs,
            CompletedAtUtc   = e.CompletedAtUtc,
            HitCount         = e.HitCount,
        };
}
