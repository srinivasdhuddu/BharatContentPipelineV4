-- =====================================================================
-- BNOS05_AudienceTraces — IntelligenceService schema expansion
-- =====================================================================
-- Owner:   IntelligenceService (single writer per ADR-0010).
-- Schema:  intel.*
-- Layer:   BNOS Commit 14 (Heuristic Audience Model — closes critic gap G2).
-- Idempotent: yes — every CREATE is guarded.
-- Reversible: drop the new table.
-- =====================================================================

-- ─── intel.AudienceTraces ────────────────────────────────────────────
IF OBJECT_ID('intel.AudienceTraces', 'U') IS NULL
BEGIN
    CREATE TABLE intel.AudienceTraces (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NarrativePlanId    UNIQUEIDENTIFIER NOT NULL,
        JobId              UNIQUEIDENTIFIER NOT NULL,
        StepIndex          INT              NOT NULL,
        CurrentTimeSeconds INT              NOT NULL,
        Engagement         FLOAT            NOT NULL,
        EmotionalResonance FLOAT            NOT NULL,
        CognitiveLoad      FLOAT            NOT NULL,
        Fatigue            FLOAT            NOT NULL,
        SimulatorName      NVARCHAR(80)     NOT NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_intel_AudienceTraces_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_intel_AudienceTraces_Plan      ON intel.AudienceTraces(NarrativePlanId);
    CREATE INDEX IX_intel_AudienceTraces_Job       ON intel.AudienceTraces(JobId);
    CREATE INDEX IX_intel_AudienceTraces_Plan_Step ON intel.AudienceTraces(NarrativePlanId, StepIndex);
END;
