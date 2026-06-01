-- =============================================================================
-- RELI.3 + RELI.6 — SQL DDL for idempotency + saga persistence.
-- Owning database: BharatPipelineV3 (canonical).  Each microservice that needs
-- these schemas runs the corresponding subset on first migration.
-- Idempotent: each statement guards on metadata.
-- =============================================================================

IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'idem')
    EXEC ('CREATE SCHEMA idem');
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ProcessedMessages' AND schema_id = SCHEMA_ID('idem'))
BEGIN
    CREATE TABLE idem.ProcessedMessages
    (
        Consumer        NVARCHAR(128)    NOT NULL,
        MessageId       UNIQUEIDENTIFIER NOT NULL,
        ProcessedAtUtc  DATETIME2(3)     NOT NULL CONSTRAINT DF_ProcessedMessages_ProcessedAtUtc DEFAULT (SYSUTCDATETIME()),
        ExpiresAtUtc    DATETIME2(3)     NOT NULL,
        CONSTRAINT PK_ProcessedMessages PRIMARY KEY CLUSTERED (Consumer, MessageId)
    );
    CREATE INDEX IX_ProcessedMessages_ExpiresAtUtc ON idem.ProcessedMessages (ExpiresAtUtc);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'saga')
    EXEC ('CREATE SCHEMA saga');
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SagaInstances' AND schema_id = SCHEMA_ID('saga'))
BEGIN
    CREATE TABLE saga.SagaInstances
    (
        SagaId          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SagaInstances PRIMARY KEY,
        SagaType        NVARCHAR(128)    NOT NULL,
        CorrelationId   UNIQUEIDENTIFIER NOT NULL,
        StateJson       NVARCHAR(MAX)    NOT NULL,
        [Version]       INT              NOT NULL CONSTRAINT DF_SagaInstances_Version DEFAULT (1),
        CreatedAtUtc    DATETIME2(3)     NOT NULL CONSTRAINT DF_SagaInstances_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
        UpdatedAtUtc    DATETIME2(3)     NOT NULL CONSTRAINT DF_SagaInstances_UpdatedAtUtc DEFAULT (SYSUTCDATETIME()),
        Completed       BIT              NOT NULL CONSTRAINT DF_SagaInstances_Completed DEFAULT (0)
    );
    CREATE UNIQUE INDEX UX_SagaInstances_Type_Correlation ON saga.SagaInstances (SagaType, CorrelationId);
END;
GO

-- Transactional outbox: rows committed inside the same TX as the saga state update.
-- A separate dispatcher (per service) reads + publishes + marks Sent.
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'Outbox' AND schema_id = SCHEMA_ID('saga'))
BEGIN
    CREATE TABLE saga.Outbox
    (
        OutboxId        BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Outbox PRIMARY KEY,
        SagaId          UNIQUEIDENTIFIER NULL,
        Exchange        NVARCHAR(64)     NOT NULL,
        RoutingKey      NVARCHAR(256)    NOT NULL,
        PayloadJson     NVARCHAR(MAX)    NOT NULL,
        CorrelationId   UNIQUEIDENTIFIER NOT NULL,
        CausationId     UNIQUEIDENTIFIER NOT NULL,
        SchemaVersion   INT              NOT NULL,
        CreatedAtUtc    DATETIME2(3)     NOT NULL CONSTRAINT DF_Outbox_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
        Sent            BIT              NOT NULL CONSTRAINT DF_Outbox_Sent DEFAULT (0),
        SentAtUtc       DATETIME2(3)     NULL
    );
    CREATE INDEX IX_Outbox_Sent_CreatedAtUtc ON saga.Outbox (Sent, CreatedAtUtc) WHERE Sent = 0;
END;
GO
