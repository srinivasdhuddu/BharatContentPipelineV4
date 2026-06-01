-- =====================================================================
-- BNOS04_IntentConstraints — IntelligenceService schema expansion
-- =====================================================================
-- Owner:   IntelligenceService (single writer per ADR-0010).
-- Schema:  intel.*
-- Layer:   BNOS Commit 13 (Intent Primitives Layer — closes critic gap G1).
-- Idempotent: yes — every CREATE is guarded.
-- Reversible: drop the new table.
-- =====================================================================

-- ─── intel.IntentConstraints ─────────────────────────────────────────
IF OBJECT_ID('intel.IntentConstraints', 'U') IS NULL
BEGIN
    CREATE TABLE intel.IntentConstraints (
        Id              UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NarrativePlanId UNIQUEIDENTIFIER NOT NULL,
        Theme           NVARCHAR(300)    NOT NULL,
        CoreConflict    NVARCHAR(500)    NOT NULL,
        StakesLevel     FLOAT            NOT NULL,
        Urgency         FLOAT            NOT NULL,
        EmotionalWeight FLOAT            NOT NULL,
        CreatedAt       DATETIME2        NOT NULL CONSTRAINT DF_intel_IntentConstraints_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_intel_IntentConstraints_Plan ON intel.IntentConstraints(NarrativePlanId);
END;
