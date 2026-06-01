-- AL3 — Asset Library V1 metadata migration.
--
-- Extends ai.AssetRegistry with 8 new columns + creates 3 new tables
-- (ai.AssetUsageEvents, ai.AssetGenerationProposals, ai.AssetPredictiveQueue)
-- + filtered index on ClipEmbeddingJson IS NOT NULL (MLN.1 pre-wire).
--
-- Idempotent: every change wrapped in IF NOT EXISTS / IF COL_LENGTH IS NULL
-- so the script is safe to re-run.  Drop is the inverse (see DropSql in
-- AssetLibraryV1Migration.cs) — round-trip apply→drop→re-apply is the gate.
--
-- Schema 'ai' is owned by AssetIntelligenceService (ADR-0010, single-writer).
-- Reason-trace Ns="asset.library.v1.migration".

------------------------------------------------------------------------------
-- 1. Ensure schema 'ai' exists
------------------------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'ai')
    EXEC('CREATE SCHEMA ai');
GO

------------------------------------------------------------------------------
-- 2. Ensure ai.AssetRegistry exists (matches Program.cs ensure-schema baseline)
------------------------------------------------------------------------------
IF OBJECT_ID(N'ai.AssetRegistry', N'U') IS NULL
BEGIN
    CREATE TABLE ai.AssetRegistry (
        Id                UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        Kind              NVARCHAR(40)     NOT NULL,
        Name              NVARCHAR(200)    NOT NULL,
        Version           INT              NOT NULL,
        Nativity          NVARCHAR(40)     NOT NULL,
        StyleHash         NVARCHAR(80)     NOT NULL,
        ClipEmbeddingJson NVARCHAR(MAX)    NULL,
        QualityScore      REAL             NULL,
        RelativePath      NVARCHAR(500)    NOT NULL,
        CreatedAtUtc      DATETIME2        NOT NULL CONSTRAINT DF_ai_AssetRegistry_CreatedAtUtc DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_ai_AssetRegistry_Key ON ai.AssetRegistry(Kind, Name, Nativity, StyleHash);
END;
GO

------------------------------------------------------------------------------
-- 3. AL3 column extensions on ai.AssetRegistry
------------------------------------------------------------------------------
IF COL_LENGTH(N'ai.AssetRegistry', N'KindEnum') IS NULL
    ALTER TABLE ai.AssetRegistry ADD KindEnum INT NOT NULL CONSTRAINT DF_ai_AssetRegistry_KindEnum DEFAULT (0);
GO
IF COL_LENGTH(N'ai.AssetRegistry', N'NativityFamilyPath') IS NULL
    ALTER TABLE ai.AssetRegistry ADD NativityFamilyPath NVARCHAR(256) NULL;
GO
IF COL_LENGTH(N'ai.AssetRegistry', N'CulturalCueJson') IS NULL
    ALTER TABLE ai.AssetRegistry ADD CulturalCueJson NVARCHAR(MAX) NULL;
GO
IF COL_LENGTH(N'ai.AssetRegistry', N'CanonicalPath') IS NULL
    ALTER TABLE ai.AssetRegistry ADD CanonicalPath NVARCHAR(512) NULL;
GO
IF COL_LENGTH(N'ai.AssetRegistry', N'StoryFitnessJson') IS NULL
    ALTER TABLE ai.AssetRegistry ADD StoryFitnessJson NVARCHAR(MAX) NULL;
GO
IF COL_LENGTH(N'ai.AssetRegistry', N'ProvenanceJson') IS NULL
    ALTER TABLE ai.AssetRegistry ADD ProvenanceJson NVARCHAR(MAX) NULL;
GO
IF COL_LENGTH(N'ai.AssetRegistry', N'PlaceholderFor') IS NULL
    ALTER TABLE ai.AssetRegistry ADD PlaceholderFor NVARCHAR(128) NULL;
GO
IF COL_LENGTH(N'ai.AssetRegistry', N'SchemaVersion') IS NULL
    ALTER TABLE ai.AssetRegistry ADD SchemaVersion INT NOT NULL CONSTRAINT DF_ai_AssetRegistry_SchemaVersion DEFAULT (1);
GO

------------------------------------------------------------------------------
-- 4. Filtered index on ClipEmbeddingJson IS NOT NULL (MLN.1 promote-only ranker
--    only consults rows that already have an embedding)
------------------------------------------------------------------------------
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_ai_AssetRegistry_ClipEmbedding_NotNull'
      AND object_id = OBJECT_ID(N'ai.AssetRegistry'))
    CREATE INDEX IX_ai_AssetRegistry_ClipEmbedding_NotNull
        ON ai.AssetRegistry(Kind, Nativity)
        WHERE ClipEmbeddingJson IS NOT NULL;
GO

------------------------------------------------------------------------------
-- 5. ai.AssetUsageEvents — Story-Fitness Learning write target
------------------------------------------------------------------------------
IF OBJECT_ID(N'ai.AssetUsageEvents', N'U') IS NULL
BEGIN
    CREATE TABLE ai.AssetUsageEvents (
        Id                    UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        AssetId               UNIQUEIDENTIFIER NOT NULL,
        JobId                 UNIQUEIDENTIFIER NOT NULL,
        StoryId               NVARCHAR(120)    NOT NULL,
        Nativity              NVARCHAR(40)     NOT NULL,
        Mood                  NVARCHAR(80)     NULL,
        Verdict               NVARCHAR(40)     NOT NULL,
        QualityScoreObserved  REAL             NULL,
        ReasonTrace           NVARCHAR(MAX)    NULL,
        OccurredUtc           DATETIME2        NOT NULL CONSTRAINT DF_ai_AssetUsageEvents_OccurredUtc DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_ai_AssetUsageEvents_Asset_Occurred ON ai.AssetUsageEvents(AssetId, OccurredUtc DESC);
END;
GO

------------------------------------------------------------------------------
-- 6. ai.AssetGenerationProposals — Drift Detector write target
------------------------------------------------------------------------------
IF OBJECT_ID(N'ai.AssetGenerationProposals', N'U') IS NULL
BEGIN
    CREATE TABLE ai.AssetGenerationProposals (
        Id                   UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        ProposedKind         NVARCHAR(40)     NOT NULL,
        ProposedName         NVARCHAR(200)    NOT NULL,
        ProposedNativity     NVARCHAR(40)     NOT NULL,
        EvidenceJson         NVARCHAR(MAX)    NOT NULL,
        EvidenceUsageCount   INT              NOT NULL CONSTRAINT DF_ai_AssetGenerationProposals_EvidenceUsageCount DEFAULT (0),
        ProposedUtc          DATETIME2        NOT NULL CONSTRAINT DF_ai_AssetGenerationProposals_ProposedUtc DEFAULT (SYSUTCDATETIME()),
        OperatorVerdict      NVARCHAR(20)     NOT NULL CONSTRAINT DF_ai_AssetGenerationProposals_OperatorVerdict DEFAULT (N'Pending'),
        ResolvedAssetId      UNIQUEIDENTIFIER NULL
    );
    CREATE INDEX IX_ai_AssetGenerationProposals_Verdict_Proposed
        ON ai.AssetGenerationProposals(OperatorVerdict, ProposedUtc DESC);
END;
GO

------------------------------------------------------------------------------
-- 7. ai.AssetPredictiveQueue — Predictive scheduler queue
------------------------------------------------------------------------------
IF OBJECT_ID(N'ai.AssetPredictiveQueue', N'U') IS NULL
BEGIN
    CREATE TABLE ai.AssetPredictiveQueue (
        Id              UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        JobId           UNIQUEIDENTIFIER NOT NULL,
        KindEnum        INT              NOT NULL,
        Name            NVARCHAR(200)    NOT NULL,
        Nativity        NVARCHAR(40)     NOT NULL,
        Priority        INT              NOT NULL CONSTRAINT DF_ai_AssetPredictiveQueue_Priority DEFAULT (0),
        EnqueuedUtc     DATETIME2        NOT NULL CONSTRAINT DF_ai_AssetPredictiveQueue_EnqueuedUtc DEFAULT (SYSUTCDATETIME()),
        StartedUtc      DATETIME2        NULL,
        CompletedUtc    DATETIME2        NULL,
        ResultAssetId   UNIQUEIDENTIFIER NULL
    );
    CREATE INDEX IX_ai_AssetPredictiveQueue_Started_Priority
        ON ai.AssetPredictiveQueue(StartedUtc, Priority DESC);
END;
GO
