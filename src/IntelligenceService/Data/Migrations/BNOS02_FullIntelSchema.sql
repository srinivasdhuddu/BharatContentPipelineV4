-- =====================================================================
-- BNOS02_FullIntelSchema — IntelligenceService schema expansion
-- =====================================================================
-- Owner:   IntelligenceService (single writer per ADR-0010).
-- Schema:  intel.*
-- Layer:   BNOS Commit 7b (full intel schema for the Cinematic Conductor).
-- Idempotent: yes — every CREATE / ALTER is guarded.
-- Reversible: drop the new tables; the additive columns on
--             CharacterIdentities are nullable so are safe to leave.
-- =====================================================================

-- ─── intel.Shots ─────────────────────────────────────────────────────
IF OBJECT_ID('intel.Shots', 'U') IS NULL
BEGIN
    CREATE TABLE intel.Shots (
        Id                UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NarrativePlanId   UNIQUEIDENTIFIER NOT NULL,
        BeatId            UNIQUEIDENTIFIER NOT NULL,
        ShotKey           NVARCHAR(200)    NOT NULL,
        OrderInBeat       INT              NOT NULL,
        Type              INT              NOT NULL,
        DurationSeconds   INT              NOT NULL,
        CameraMove        INT              NOT NULL,
        LensMm            INT              NOT NULL,
        Notes             NVARCHAR(MAX)    NULL,
        StyleProfileName  NVARCHAR(200)    NOT NULL,
        CreatedAt         DATETIME2        NOT NULL CONSTRAINT DF_intel_Shots_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_intel_Shots_Plan_Key  ON intel.Shots(NarrativePlanId, ShotKey);
    CREATE INDEX        IX_intel_Shots_Beat_Order ON intel.Shots(BeatId, OrderInBeat);
END;

-- ─── intel.ConversationGraphs (aggregate row, JSON children) ─────────
IF OBJECT_ID('intel.ConversationGraphs', 'U') IS NULL
BEGIN
    CREATE TABLE intel.ConversationGraphs (
        Id              UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NarrativePlanId UNIQUEIDENTIFIER NOT NULL,
        BeatId          UNIQUEIDENTIFIER NOT NULL,
        GraphKey        NVARCHAR(200)    NOT NULL,
        TurnsJson       NVARCHAR(MAX)    NOT NULL CONSTRAINT DF_intel_ConvGraphs_TurnsJson DEFAULT ('[]'),
        EdgesJson       NVARCHAR(MAX)    NOT NULL CONSTRAINT DF_intel_ConvGraphs_EdgesJson DEFAULT ('[]'),
        CreatedAt       DATETIME2        NOT NULL CONSTRAINT DF_intel_ConvGraphs_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_intel_ConvGraphs_Plan_Key ON intel.ConversationGraphs(NarrativePlanId, GraphKey);
    CREATE INDEX        IX_intel_ConvGraphs_Beat    ON intel.ConversationGraphs(BeatId);
END;

-- ─── intel.AssetPriorityNodes ────────────────────────────────────────
IF OBJECT_ID('intel.AssetPriorityNodes', 'U') IS NULL
BEGIN
    CREATE TABLE intel.AssetPriorityNodes (
        Id              UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NarrativePlanId UNIQUEIDENTIFIER NOT NULL,
        AssetKey        NVARCHAR(300)    NOT NULL,
        PriorityScore   FLOAT            NOT NULL,
        Tier            INT              NOT NULL,
        CreatedAt       DATETIME2        NOT NULL CONSTRAINT DF_intel_AssetPrio_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_intel_AssetPrio_Plan_Key ON intel.AssetPriorityNodes(NarrativePlanId, AssetKey);
    CREATE INDEX        IX_intel_AssetPrio_Tier    ON intel.AssetPriorityNodes(Tier);
END;

-- ─── intel.AssetReadinessSchedules ───────────────────────────────────
IF OBJECT_ID('intel.AssetReadinessSchedules', 'U') IS NULL
BEGIN
    CREATE TABLE intel.AssetReadinessSchedules (
        Id              UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NarrativePlanId UNIQUEIDENTIFIER NOT NULL,
        AssetKey        NVARCHAR(300)    NOT NULL,
        ReadyAtSeconds  INT              NOT NULL,
        IsReady         BIT              NOT NULL CONSTRAINT DF_intel_AssetReady_IsReady DEFAULT (0),
        CreatedAt       DATETIME2        NOT NULL CONSTRAINT DF_intel_AssetReady_CreatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedAt       DATETIME2        NOT NULL CONSTRAINT DF_intel_AssetReady_UpdatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_intel_AssetReady_Plan_Key ON intel.AssetReadinessSchedules(NarrativePlanId, AssetKey);
END;

-- ─── intel.LabFeedbackEvents ─────────────────────────────────────────
IF OBJECT_ID('intel.LabFeedbackEvents', 'U') IS NULL
BEGIN
    CREATE TABLE intel.LabFeedbackEvents (
        Id           UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        JobId        UNIQUEIDENTIFIER NOT NULL,
        ScorerName   NVARCHAR(80)     NOT NULL,
        Score        FLOAT            NOT NULL,
        ThresholdMet BIT              NOT NULL,
        PayloadJson  NVARCHAR(MAX)    NOT NULL CONSTRAINT DF_intel_LabFeedback_PayloadJson DEFAULT ('{}'),
        CreatedAt    DATETIME2        NOT NULL CONSTRAINT DF_intel_LabFeedback_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_intel_LabFeedback_Job    ON intel.LabFeedbackEvents(JobId);
    CREATE INDEX IX_intel_LabFeedback_Scorer ON intel.LabFeedbackEvents(ScorerName);
END;

-- ─── intel.DecisionTrainingExamples ──────────────────────────────────
IF OBJECT_ID('intel.DecisionTrainingExamples', 'U') IS NULL
BEGIN
    CREATE TABLE intel.DecisionTrainingExamples (
        Id          UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        FeatureJson NVARCHAR(MAX)    NOT NULL CONSTRAINT DF_intel_DecTrain_FeatureJson DEFAULT ('{}'),
        LabelJson   NVARCHAR(MAX)    NOT NULL CONSTRAINT DF_intel_DecTrain_LabelJson DEFAULT ('{}'),
        Source      NVARCHAR(80)     NOT NULL,
        CreatedAt   DATETIME2        NOT NULL CONSTRAINT DF_intel_DecTrain_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_intel_DecTrain_Source ON intel.DecisionTrainingExamples(Source);
END;

-- ─── intel.DecisionPredictions ───────────────────────────────────────
IF OBJECT_ID('intel.DecisionPredictions', 'U') IS NULL
BEGIN
    CREATE TABLE intel.DecisionPredictions (
        Id            UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        FeatureHash   NVARCHAR(128)    NOT NULL,
        Prediction    NVARCHAR(500)    NOT NULL,
        ConfidencePct FLOAT            NOT NULL,
        CreatedAt     DATETIME2        NOT NULL CONSTRAINT DF_intel_DecPred_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_intel_DecPred_Hash ON intel.DecisionPredictions(FeatureHash);
END;

-- ─── intel.SceneRenderPlans ──────────────────────────────────────────
IF OBJECT_ID('intel.SceneRenderPlans', 'U') IS NULL
BEGIN
    CREATE TABLE intel.SceneRenderPlans (
        Id              UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NarrativePlanId UNIQUEIDENTIFIER NOT NULL,
        SceneKey        NVARCHAR(200)    NOT NULL,
        RenderEngine    NVARCHAR(80)     NOT NULL,
        BlueprintJson   NVARCHAR(MAX)    NOT NULL CONSTRAINT DF_intel_SceneRender_BlueprintJson DEFAULT ('{}'),
        PriorityTier    INT              NOT NULL,
        CreatedAt       DATETIME2        NOT NULL CONSTRAINT DF_intel_SceneRender_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_intel_SceneRender_Plan_Key ON intel.SceneRenderPlans(NarrativePlanId, SceneKey);
    CREATE INDEX        IX_intel_SceneRender_Tier    ON intel.SceneRenderPlans(PriorityTier);
END;

-- ─── intel.CharacterIdentities — additive ADR-0011 axes ──────────────
IF COL_LENGTH('intel.CharacterIdentities', 'VoicePresetId') IS NULL
    ALTER TABLE intel.CharacterIdentities ADD VoicePresetId NVARCHAR(200) NULL;
IF COL_LENGTH('intel.CharacterIdentities', 'AppearanceJson') IS NULL
    ALTER TABLE intel.CharacterIdentities ADD AppearanceJson NVARCHAR(MAX) NULL;
IF COL_LENGTH('intel.CharacterIdentities', 'BehaviourTagsJson') IS NULL
    ALTER TABLE intel.CharacterIdentities ADD BehaviourTagsJson NVARCHAR(MAX) NULL;
