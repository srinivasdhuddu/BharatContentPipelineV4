-- =====================================================================
-- BNOS03_MeasuredArtifactScores — IntelligenceService schema expansion
-- =====================================================================
-- Owner:   IntelligenceService (single writer per ADR-0010).
-- Schema:  intel.*
-- Layer:   BNOS Commit 8b (objective post-render scoring — critic's ask).
-- Idempotent: yes — every CREATE is guarded.
-- Reversible: drop the new table.
-- =====================================================================

-- ─── intel.MeasuredArtifactScores ────────────────────────────────────
IF OBJECT_ID('intel.MeasuredArtifactScores', 'U') IS NULL
BEGIN
    CREATE TABLE intel.MeasuredArtifactScores (
        Id              UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        JobId           UNIQUEIDENTIFIER NOT NULL,
        NarrativePlanId UNIQUEIDENTIFIER NULL,
        ArtifactKey     NVARCHAR(300)    NOT NULL,
        ScorerName      NVARCHAR(80)     NOT NULL,
        Score           FLOAT            NOT NULL,
        ThresholdMet    BIT              NOT NULL,
        DiagnosticsJson NVARCHAR(MAX)    NOT NULL CONSTRAINT DF_intel_MeasArt_DiagJson  DEFAULT ('{}'),
        MeasuredAt      DATETIME2        NOT NULL CONSTRAINT DF_intel_MeasArt_MeasuredAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_intel_MeasArt_Job        ON intel.MeasuredArtifactScores(JobId);
    CREATE INDEX IX_intel_MeasArt_Plan       ON intel.MeasuredArtifactScores(NarrativePlanId);
    CREATE INDEX IX_intel_MeasArt_Scorer     ON intel.MeasuredArtifactScores(ScorerName);
    CREATE INDEX IX_intel_MeasArt_Job_Scorer ON intel.MeasuredArtifactScores(JobId, ScorerName);
END;
