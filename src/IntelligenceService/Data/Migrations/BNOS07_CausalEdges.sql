-- =====================================================================
-- BNOS07_CausalEdges — IntelligenceService schema expansion
-- =====================================================================
-- Owner:   IntelligenceService (single writer per ADR-0010).
-- Schema:  intel.*
-- Layer:   BNOS Commit 16b (Causal Entity Layer / UNPE-lite — closes critic gap G4).
-- Idempotent: yes — every CREATE is guarded.
-- Reversible: drop the new table.
-- =====================================================================

IF OBJECT_ID('intel.CausalEdges', 'U') IS NULL
BEGIN
    CREATE TABLE intel.CausalEdges (
        Id              UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NarrativePlanId UNIQUEIDENTIFIER NOT NULL,
        JobId           UNIQUEIDENTIFIER NOT NULL,
        NodeId          NVARCHAR(120)    NULL,
        SourceEntityId  NVARCHAR(120)    NOT NULL,
        RuleName        NVARCHAR(120)    NOT NULL,
        TargetEntityId  NVARCHAR(120)    NOT NULL,
        EnergyDelta     FLOAT            NOT NULL,
        StabilityDelta  FLOAT            NOT NULL,
        AggressionDelta FLOAT            NOT NULL,
        ReactivityDelta FLOAT            NOT NULL,
        Depth           INT              NOT NULL,
        CreatedAt       DATETIME2        NOT NULL CONSTRAINT DF_intel_CausalEdges_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_intel_CausalEdges_Plan      ON intel.CausalEdges(NarrativePlanId);
    CREATE INDEX IX_intel_CausalEdges_Job       ON intel.CausalEdges(JobId);
    CREATE INDEX IX_intel_CausalEdges_Plan_Node ON intel.CausalEdges(NarrativePlanId, NodeId);
END;
