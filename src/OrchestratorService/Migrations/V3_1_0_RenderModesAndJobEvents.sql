-- ═══════════════════════════════════════════════════════════════════════════════
-- BharatContentPipelineV3.1 — Migration V3.1.0
-- Cinematic Cognitive Engine: RenderMode on Jobs + append-only JobEvents log.
-- Safe to run on existing v2.x databases: additive only, no data rewrite.
-- ═══════════════════════════════════════════════════════════════════════════════

-- 1) Jobs.RenderModes (int, default 0 = RenderMode.Slideshow)
IF COL_LENGTH('dbo.Jobs', 'RenderModes') IS NULL
BEGIN
    ALTER TABLE dbo.Jobs
    ADD RenderModes INT NOT NULL CONSTRAINT DF_Jobs_RenderModes DEFAULT(0);
END
GO

-- 2) JobEvents: append-only event log for the event-sourced orchestrator.
IF OBJECT_ID('dbo.JobEvents', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.JobEvents (
        Id                BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        JobId             UNIQUEIDENTIFIER    NOT NULL,
        Sequence          BIGINT              NOT NULL,
        [Type]            NVARCHAR(64)        NOT NULL,
        CreatedAt         DATETIME2           NOT NULL CONSTRAINT DF_JobEvents_CreatedAt DEFAULT (SYSUTCDATETIME()),
        PayloadJson       NVARCHAR(MAX)       NOT NULL CONSTRAINT DF_JobEvents_Payload   DEFAULT(N''),
        WorldStateVersion INT                 NULL
    );

    -- Append-only safety: monotonic Sequence per job.
    CREATE UNIQUE INDEX UX_JobEvents_Job_Sequence ON dbo.JobEvents (JobId, Sequence);
    CREATE INDEX IX_JobEvents_JobId     ON dbo.JobEvents (JobId);
    CREATE INDEX IX_JobEvents_CreatedAt ON dbo.JobEvents (CreatedAt);
END
GO

-- 3) Trigger: prevent UPDATE/DELETE on JobEvents (append-only guarantee).
IF OBJECT_ID('dbo.TR_JobEvents_NoMutate', 'TR') IS NULL
BEGIN
    EXEC('
        CREATE TRIGGER dbo.TR_JobEvents_NoMutate
        ON dbo.JobEvents
        INSTEAD OF UPDATE, DELETE
        AS
        BEGIN
            RAISERROR(''JobEvents is append-only.'', 16, 1);
            ROLLBACK TRANSACTION;
        END
    ');
END
GO
