-- =====================================================================
-- BNOS01_Initial — IntelligenceService schema bootstrap
-- =====================================================================
-- Owner:   IntelligenceService (single writer per ADR-0010).
-- Schema:  intel.*
-- Layer:   BNOS Commit 2 (Beat-based Script IR + IntelligenceService scaffold).
-- Idempotent: yes — every CREATE is guarded by IF OBJECT_ID(...) IS NULL.
-- Reversible: drop with `DROP SCHEMA intel` after dropping all intel.* tables.
-- =====================================================================

IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'intel')
    EXEC('CREATE SCHEMA intel');

-- ─── intel.NarrativePlans (root aggregate) ───────────────────────────
IF OBJECT_ID('intel.NarrativePlans', 'U') IS NULL
BEGIN
    CREATE TABLE intel.NarrativePlans (
        Id                   UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        Title                NVARCHAR(300)    NOT NULL,
        OneLineSentence      NVARCHAR(MAX)    NOT NULL,
        TotalDurationSeconds INT              NOT NULL,
        JobId                UNIQUEIDENTIFIER NULL,
        Language             NVARCHAR(50)     NULL,
        ContentHash          NVARCHAR(128)    NOT NULL,
        CreatedAt            DATETIME2        NOT NULL CONSTRAINT DF_intel_NarrativePlans_CreatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedAt            DATETIME2        NOT NULL CONSTRAINT DF_intel_NarrativePlans_UpdatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_intel_NarrativePlans_JobId       ON intel.NarrativePlans(JobId);
    CREATE INDEX IX_intel_NarrativePlans_ContentHash ON intel.NarrativePlans(ContentHash);
END;

-- ─── intel.NarrativeNodes ────────────────────────────────────────────
IF OBJECT_ID('intel.NarrativeNodes', 'U') IS NULL
BEGIN
    CREATE TABLE intel.NarrativeNodes (
        Id              UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NarrativePlanId UNIQUEIDENTIFIER NOT NULL,
        NodeKey         NVARCHAR(200)    NOT NULL,
        NodeType        INT              NOT NULL,
        Phase           INT              NOT NULL,
        DurationSeconds INT              NOT NULL,
        Emotion         NVARCHAR(80)     NOT NULL,
        CharactersCsv   NVARCHAR(1000)   NOT NULL,
        PayloadJson     NVARCHAR(MAX)    NULL,
        CreatedAt       DATETIME2        NOT NULL CONSTRAINT DF_intel_NarrativeNodes_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_intel_NarrativeNodes_Plan_Key
        ON intel.NarrativeNodes(NarrativePlanId, NodeKey);
END;

-- ─── intel.NarrativeEdges ────────────────────────────────────────────
IF OBJECT_ID('intel.NarrativeEdges', 'U') IS NULL
BEGIN
    CREATE TABLE intel.NarrativeEdges (
        Id              UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NarrativePlanId UNIQUEIDENTIFIER NOT NULL,
        FromNodeKey     NVARCHAR(200)    NOT NULL,
        ToNodeKey       NVARCHAR(200)    NOT NULL,
        EdgeKind        INT              NOT NULL,
        Dependency      INT              NOT NULL,
        Rule            NVARCHAR(200)    NULL,
        CreatedAt       DATETIME2        NOT NULL CONSTRAINT DF_intel_NarrativeEdges_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_intel_NarrativeEdges_Plan_FromTo
        ON intel.NarrativeEdges(NarrativePlanId, FromNodeKey, ToNodeKey);
END;

-- ─── intel.ScriptScenes ──────────────────────────────────────────────
IF OBJECT_ID('intel.ScriptScenes', 'U') IS NULL
BEGIN
    CREATE TABLE intel.ScriptScenes (
        Id               UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NarrativePlanId  UNIQUEIDENTIFIER NOT NULL,
        SceneKey         NVARCHAR(200)    NOT NULL,
        OrderInPlan      INT              NOT NULL,
        Title            NVARCHAR(300)    NOT NULL,
        DurationSeconds  INT              NOT NULL,
        Phase            INT              NOT NULL,
        Emotion          NVARCHAR(80)     NOT NULL,
        CharactersCsv    NVARCHAR(1000)   NOT NULL,
        NarrativeNodeKey NVARCHAR(200)    NULL,
        CreatedAt        DATETIME2        NOT NULL CONSTRAINT DF_intel_ScriptScenes_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_intel_ScriptScenes_Plan_Key   ON intel.ScriptScenes(NarrativePlanId, SceneKey);
    CREATE INDEX        IX_intel_ScriptScenes_Plan_Order ON intel.ScriptScenes(NarrativePlanId, OrderInPlan);
END;

-- ─── intel.Beats ─────────────────────────────────────────────────────
IF OBJECT_ID('intel.Beats', 'U') IS NULL
BEGIN
    CREATE TABLE intel.Beats (
        Id                  UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NarrativePlanId     UNIQUEIDENTIFIER NOT NULL,
        ScriptSceneId       UNIQUEIDENTIFIER NOT NULL,
        BeatKey             NVARCHAR(200)    NOT NULL,
        OrderInScene        INT              NOT NULL,
        Kind                INT              NOT NULL,
        DurationSeconds     INT              NOT NULL,
        Emotion             NVARCHAR(80)     NOT NULL,
        CharactersCsv       NVARCHAR(1000)   NOT NULL,
        DialogueText        NVARCHAR(MAX)    NULL,
        ActionDescription   NVARCHAR(MAX)    NULL,
        VisualDescription   NVARCHAR(MAX)    NULL,
        NarrativeNodeKey    NVARCHAR(200)    NULL,
        CreatedAt           DATETIME2        NOT NULL CONSTRAINT DF_intel_Beats_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_intel_Beats_Scene_Key   ON intel.Beats(ScriptSceneId, BeatKey);
    CREATE INDEX        IX_intel_Beats_Scene_Order ON intel.Beats(ScriptSceneId, OrderInScene);
END;

-- ─── intel.CharacterIdentities (STUB — full schema in BNOS02) ────────
IF OBJECT_ID('intel.CharacterIdentities', 'U') IS NULL
BEGIN
    CREATE TABLE intel.CharacterIdentities (
        Id            UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        CharacterKey  NVARCHAR(200)    NOT NULL,
        DisplayName   NVARCHAR(300)    NOT NULL,
        StyleHash     NVARCHAR(128)    NOT NULL CONSTRAINT DF_intel_CharacterIdentities_StyleHash DEFAULT (''),
        Description   NVARCHAR(MAX)    NULL,
        CreatedAt     DATETIME2        NOT NULL CONSTRAINT DF_intel_CharacterIdentities_CreatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedAt     DATETIME2        NOT NULL CONSTRAINT DF_intel_CharacterIdentities_UpdatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_intel_CharacterIdentities_Key ON intel.CharacterIdentities(CharacterKey);
END;

-- ─── intel.ScriptCharacters (link table) ─────────────────────────────
IF OBJECT_ID('intel.ScriptCharacters', 'U') IS NULL
BEGIN
    CREATE TABLE intel.ScriptCharacters (
        Id                  UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NarrativePlanId     UNIQUEIDENTIFIER NOT NULL,
        CharacterIdentityId UNIQUEIDENTIFIER NOT NULL,
        CharacterKey        NVARCHAR(200)    NOT NULL,
        CreatedAt           DATETIME2        NOT NULL CONSTRAINT DF_intel_ScriptCharacters_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_intel_ScriptCharacters_Plan_Key
        ON intel.ScriptCharacters(NarrativePlanId, CharacterKey);
END;

-- ─── intel.NarrativeMutations (STUB — full impl in BNOS Commit 8) ────
IF OBJECT_ID('intel.NarrativeMutations', 'U') IS NULL
BEGIN
    CREATE TABLE intel.NarrativeMutations (
        Id                       UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NarrativePlanId          UNIQUEIDENTIFIER NOT NULL,
        TriggeringValidatorLabel NVARCHAR(200)    NOT NULL,
        Strategy                 NVARCHAR(200)    NOT NULL,
        IterationNumber          INT              NOT NULL,
        DiagnosticMessage        NVARCHAR(MAX)    NULL,
        CreatedAt                DATETIME2        NOT NULL CONSTRAINT DF_intel_NarrativeMutations_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_intel_NarrativeMutations_Plan ON intel.NarrativeMutations(NarrativePlanId);
END;

-- ─── intel.AuditTrailEntries ─────────────────────────────────────────
IF OBJECT_ID('intel.AuditTrailEntries', 'U') IS NULL
BEGIN
    CREATE TABLE intel.AuditTrailEntries (
        Id            UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        Operation     NVARCHAR(200)    NOT NULL,
        AggregateId   UNIQUEIDENTIFIER NULL,
        Actor         NVARCHAR(200)    NOT NULL CONSTRAINT DF_intel_AuditTrailEntries_Actor DEFAULT ('system'),
        PayloadJson   NVARCHAR(MAX)    NOT NULL CONSTRAINT DF_intel_AuditTrailEntries_PayloadJson DEFAULT ('{}'),
        CorrelationId NVARCHAR(128)    NULL,
        CreatedAt     DATETIME2        NOT NULL CONSTRAINT DF_intel_AuditTrailEntries_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_intel_AuditTrailEntries_Operation   ON intel.AuditTrailEntries(Operation);
    CREATE INDEX IX_intel_AuditTrailEntries_Aggregate   ON intel.AuditTrailEntries(AggregateId);
END;
