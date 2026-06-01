-- =====================================================================
-- BNOS06_MemoryThreads — IntelligenceService schema expansion
-- =====================================================================
-- Owner:   IntelligenceService (single writer per ADR-0010).
-- Schema:  intel.*
-- Layer:   BNOS Commit 15 (Narrative Memory Graph — closes critic gap G3).
-- Idempotent: yes — every CREATE is guarded.
-- Reversible: drop the new table.
-- =====================================================================

IF OBJECT_ID('intel.MemoryThreads', 'U') IS NULL
BEGIN
    CREATE TABLE intel.MemoryThreads (
        Id                          UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NarrativePlanId             UNIQUEIDENTIFIER NOT NULL,
        JobId                       UNIQUEIDENTIFIER NOT NULL,
        Name                        NVARCHAR(120)    NOT NULL,
        SetupNodeId                 NVARCHAR(120)    NOT NULL,
        PayoffNodeId                NVARCHAR(120)    NULL,
        SetupTimeSeconds            INT              NOT NULL,
        ExpectedPayoffWindowSeconds INT              NULL,
        Status                      INT              NOT NULL,
        CreatedAt                   DATETIME2        NOT NULL CONSTRAINT DF_intel_MemoryThreads_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_intel_MemoryThreads_Plan      ON intel.MemoryThreads(NarrativePlanId);
    CREATE INDEX IX_intel_MemoryThreads_Job       ON intel.MemoryThreads(JobId);
    CREATE INDEX IX_intel_MemoryThreads_Plan_Name ON intel.MemoryThreads(NarrativePlanId, Name);
END;
