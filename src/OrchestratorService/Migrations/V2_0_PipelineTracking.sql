-- ══════════════════════════════════════════════════════════════════════════════
-- BharatContentPipelineV3 Database Migration Script
-- Version: 2.0 - Enhanced Pipeline Tracking
-- Date: April 2026
-- Compatible with: SQL Server, Azure SQL, PostgreSQL (with minor adjustments)
-- ══════════════════════════════════════════════════════════════════════════════

-- ┌─────────────────────────────────────────────────────────────────────────────┐
-- │ TABLE 1: LanguageJobs (CORE TRACKING TABLE)                                 │
-- │ Each language = independent pipeline with stage-level status tracking       │
-- └─────────────────────────────────────────────────────────────────────────────┘

CREATE TABLE LanguageJobs (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    JobId UNIQUEIDENTIFIER NOT NULL,
    Language INT NOT NULL,
    LanguageCode NVARCHAR(10) NOT NULL,
    
    -- Stage Statuses (0=Pending, 1=Processing, 2=Completed, 3=Failed, 4=Retrying, 5=Skipped, 6=AwaitingEdit, 7=Warning)
    ScriptStatus INT NOT NULL DEFAULT 0,
    TranslationStatus INT NOT NULL DEFAULT 0,
    VoiceStatus INT NOT NULL DEFAULT 0,
    VideoStatus INT NOT NULL DEFAULT 0,
    ReviewStatus INT NOT NULL DEFAULT 0,
    UploadStatus INT NOT NULL DEFAULT 0,
    
    -- Retry Tracking
    CurrentRetryStage NVARCHAR(50) NULL,
    TotalRetryCount INT NOT NULL DEFAULT 0,
    CurrentStageRetryCount INT NOT NULL DEFAULT 0,
    MaxRetriesPerStage INT NOT NULL DEFAULT 5,
    LastErrorMessage NVARCHAR(2000) NULL,
    LastErrorCode NVARCHAR(50) NULL,
    NextRetryAt DATETIME2 NULL,
    RetryBackoffSeconds INT NOT NULL DEFAULT 0,
    
    -- Version Tracking
    CurrentScriptVersion INT NOT NULL DEFAULT 1,
    CurrentTranslationVersion INT NOT NULL DEFAULT 1,
    CurrentVoiceVersion INT NOT NULL DEFAULT 1,
    CurrentVideoVersion INT NOT NULL DEFAULT 1,
    
    -- Output Reference
    CurrentOutputId UNIQUEIDENTIFIER NULL,
    
    -- Upload Settings
    AutoUpload BIT NOT NULL DEFAULT 1,
    IsApprovedForUpload BIT NOT NULL DEFAULT 0,
    YouTubeVideoId NVARCHAR(50) NULL,
    YouTubeUrl NVARCHAR(500) NULL,
    
    -- Timestamps
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    
    CONSTRAINT FK_LanguageJobs_Jobs FOREIGN KEY (JobId) REFERENCES Jobs(Id) ON DELETE CASCADE
);

-- Indexes for LanguageJobs
CREATE INDEX IX_LanguageJobs_JobId ON LanguageJobs(JobId);
CREATE INDEX IX_LanguageJobs_Language ON LanguageJobs(Language);
CREATE UNIQUE INDEX IX_LanguageJobs_JobId_Language ON LanguageJobs(JobId, Language);
CREATE INDEX IX_LanguageJobs_NextRetryAt ON LanguageJobs(NextRetryAt) WHERE NextRetryAt IS NOT NULL;
CREATE INDEX IX_LanguageJobs_Status ON LanguageJobs(ScriptStatus, TranslationStatus, VoiceStatus, VideoStatus);

-- ┌─────────────────────────────────────────────────────────────────────────────┐
-- │ TABLE 2: StageExecutions (RETRY & AUDIT LOG)                                │
-- │ Tracks every stage execution attempt for debugging and retry logic          │
-- └─────────────────────────────────────────────────────────────────────────────┘

CREATE TABLE StageExecutions (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LanguageJobId UNIQUEIDENTIFIER NOT NULL,
    
    -- Stage Identification
    Stage NVARCHAR(50) NOT NULL,  -- Script, Translation, Voice, Video, Review, Upload
    AttemptNumber INT NOT NULL DEFAULT 1,
    Status INT NOT NULL DEFAULT 1,  -- Processing
    
    -- Timing
    StartedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CompletedAt DATETIME2 NULL,
    DurationMs BIGINT NULL,
    
    -- Error Tracking
    ErrorCode NVARCHAR(50) NULL,
    ErrorMessage NVARCHAR(2000) NULL,
    StackTrace NVARCHAR(MAX) NULL,
    
    -- Execution Context
    ServiceName NVARCHAR(100) NULL,
    ApiEndpoint NVARCHAR(500) NULL,
    RequestSummary NVARCHAR(1000) NULL,
    ResponseSummary NVARCHAR(1000) NULL,
    
    -- Retry Context
    IsRetry BIT NOT NULL DEFAULT 0,
    RetryDelaySeconds INT NULL,
    RetryReason NVARCHAR(500) NULL,
    
    -- Cost Tracking
    CostUsd DECIMAL(10,4) NULL,
    TokensConsumed INT NULL,
    CharactersProcessed INT NULL,
    
    -- Logs
    Logs NVARCHAR(MAX) NULL,
    
    CONSTRAINT FK_StageExecutions_LanguageJobs FOREIGN KEY (LanguageJobId) REFERENCES LanguageJobs(Id) ON DELETE CASCADE
);

-- Indexes for StageExecutions
CREATE INDEX IX_StageExecutions_LanguageJobId ON StageExecutions(LanguageJobId);
CREATE INDEX IX_StageExecutions_LanguageJobId_Stage ON StageExecutions(LanguageJobId, Stage);
CREATE INDEX IX_StageExecutions_StartedAt ON StageExecutions(StartedAt DESC);
CREATE INDEX IX_StageExecutions_Status ON StageExecutions(Status);

-- ┌─────────────────────────────────────────────────────────────────────────────┐
-- │ TABLE 3: ScriptVersions (VERSION HISTORY - NEVER OVERWRITE)                 │
-- │ Master script versions with full provenance tracking                         │
-- └─────────────────────────────────────────────────────────────────────────────┘

CREATE TABLE ScriptVersions (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    JobId UNIQUEIDENTIFIER NOT NULL,
    
    -- Version Info
    VersionNumber INT NOT NULL DEFAULT 1,
    IsActive BIT NOT NULL DEFAULT 1,
    
    -- Script Content
    Title NVARCHAR(500) NOT NULL,
    Description NVARCHAR(MAX) NULL,
    NarrationText NVARCHAR(MAX) NULL,
    Tags NVARCHAR(1000) NULL,
    ThumbnailText NVARCHAR(200) NULL,
    SeoKeywords NVARCHAR(1000) NULL,
    ScenesJson NVARCHAR(MAX) NULL,
    WordCount INT NOT NULL DEFAULT 0,
    
    -- Provenance
    IsManualEdit BIT NOT NULL DEFAULT 0,
    CreatedBy NVARCHAR(100) NULL,
    ChangeReason NVARCHAR(500) NULL,
    PreviousVersionId UNIQUEIDENTIFIER NULL,
    
    -- AI Generation Context
    AiModel NVARCHAR(50) NULL,
    GenerationPrompt NVARCHAR(MAX) NULL,
    GenerationCostUsd DECIMAL(10,4) NULL,
    TokensUsed INT NULL,
    
    -- Timestamps
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    
    CONSTRAINT FK_ScriptVersions_Jobs FOREIGN KEY (JobId) REFERENCES Jobs(Id) ON DELETE CASCADE
);

-- Indexes for ScriptVersions
CREATE INDEX IX_ScriptVersions_JobId ON ScriptVersions(JobId);
CREATE INDEX IX_ScriptVersions_JobId_VersionNumber ON ScriptVersions(JobId, VersionNumber);
CREATE INDEX IX_ScriptVersions_IsActive ON ScriptVersions(IsActive) WHERE IsActive = 1;

-- ┌─────────────────────────────────────────────────────────────────────────────┐
-- │ TABLE 4: TranslationVersions (PER-LANGUAGE VERSION HISTORY)                 │
-- │ Translation versions with full provenance - NEVER OVERWRITE                  │
-- └─────────────────────────────────────────────────────────────────────────────┘

CREATE TABLE TranslationVersions (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LanguageJobId UNIQUEIDENTIFIER NOT NULL,
    ScriptVersionId UNIQUEIDENTIFIER NOT NULL,
    
    -- Version Info
    VersionNumber INT NOT NULL DEFAULT 1,
    IsActive BIT NOT NULL DEFAULT 1,
    
    -- Translation Content
    TranslatedTitle NVARCHAR(500) NULL,
    TranslatedDescription NVARCHAR(MAX) NULL,
    TranslatedNarration NVARCHAR(MAX) NULL,
    TranslatedTags NVARCHAR(1000) NULL,
    TranslatedThumbnailText NVARCHAR(200) NULL,
    CharacterCount INT NOT NULL DEFAULT 0,
    
    -- Provenance
    IsManualEdit BIT NOT NULL DEFAULT 0,
    CreatedBy NVARCHAR(100) NULL,
    ChangeReason NVARCHAR(500) NULL,
    PreviousVersionId UNIQUEIDENTIFIER NULL,
    
    -- Translation Context
    TranslationService NVARCHAR(50) NULL,  -- Azure, DeepL, Manual
    TranslationCostUsd DECIMAL(10,4) NULL,
    SourceCharacters INT NULL,
    
    -- Quality Metrics
    ConfidenceScore INT NULL,
    IsHumanReviewed BIT NOT NULL DEFAULT 0,
    QualityIssuesJson NVARCHAR(MAX) NULL,
    
    -- Timestamps
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    
    CONSTRAINT FK_TranslationVersions_LanguageJobs FOREIGN KEY (LanguageJobId) REFERENCES LanguageJobs(Id) ON DELETE CASCADE,
    CONSTRAINT FK_TranslationVersions_ScriptVersions FOREIGN KEY (ScriptVersionId) REFERENCES ScriptVersions(Id) ON DELETE NO ACTION
);

-- Indexes for TranslationVersions
CREATE INDEX IX_TranslationVersions_LanguageJobId ON TranslationVersions(LanguageJobId);
CREATE INDEX IX_TranslationVersions_ScriptVersionId ON TranslationVersions(ScriptVersionId);
CREATE INDEX IX_TranslationVersions_LanguageJobId_VersionNumber ON TranslationVersions(LanguageJobId, VersionNumber);
CREATE INDEX IX_TranslationVersions_IsActive ON TranslationVersions(IsActive) WHERE IsActive = 1;

-- ┌─────────────────────────────────────────────────────────────────────────────┐
-- │ TABLE 5: LanguageJobOutputs (GENERATED OUTPUTS)                             │
-- │ Stores voice, video, thumbnail outputs per language                          │
-- └─────────────────────────────────────────────────────────────────────────────┘

CREATE TABLE LanguageJobOutputs (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LanguageJobId UNIQUEIDENTIFIER NOT NULL,
    
    -- Version Info
    VersionNumber INT NOT NULL DEFAULT 1,
    IsActive BIT NOT NULL DEFAULT 1,
    
    -- Metadata
    Title NVARCHAR(500) NULL,
    Description NVARCHAR(MAX) NULL,
    Tags NVARCHAR(MAX) NULL,
    YouTubeCategoryId NVARCHAR(20) NULL,
    PrivacyStatus NVARCHAR(20) NULL,
    
    -- Voice Output
    VoiceFilePath NVARCHAR(1000) NULL,
    VoiceUrl NVARCHAR(1000) NULL,
    VoiceDurationSeconds FLOAT NULL,
    VoiceId NVARCHAR(100) NULL,
    VoiceFileSizeBytes BIGINT NULL,
    
    -- Video Output
    VideoFilePath NVARCHAR(1000) NULL,
    VideoUrl NVARCHAR(1000) NULL,
    VideoDurationSeconds FLOAT NULL,
    VideoResolution NVARCHAR(20) NULL,
    VideoFileSizeBytes BIGINT NULL,
    
    -- Thumbnail Output
    ThumbnailFilePath NVARCHAR(1000) NULL,
    ThumbnailUrl NVARCHAR(1000) NULL,
    ThumbnailText NVARCHAR(200) NULL,
    
    -- Availability Flags
    HasTitle BIT NOT NULL DEFAULT 0,
    HasDescription BIT NOT NULL DEFAULT 0,
    HasNarration BIT NOT NULL DEFAULT 0,
    HasTags BIT NOT NULL DEFAULT 0,
    HasVoiceAudio BIT NOT NULL DEFAULT 0,
    HasVideo BIT NOT NULL DEFAULT 0,
    HasThumbnail BIT NOT NULL DEFAULT 0,
    
    -- Timestamps
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    
    CONSTRAINT FK_LanguageJobOutputs_LanguageJobs FOREIGN KEY (LanguageJobId) REFERENCES LanguageJobs(Id) ON DELETE CASCADE
);

-- Indexes for LanguageJobOutputs
CREATE INDEX IX_LanguageJobOutputs_LanguageJobId ON LanguageJobOutputs(LanguageJobId);
CREATE INDEX IX_LanguageJobOutputs_LanguageJobId_VersionNumber ON LanguageJobOutputs(LanguageJobId, VersionNumber);
CREATE INDEX IX_LanguageJobOutputs_IsActive ON LanguageJobOutputs(IsActive) WHERE IsActive = 1;

-- ┌─────────────────────────────────────────────────────────────────────────────┐
-- │ TABLE 6: CostTracking (API COST TRACKING)                                   │
-- │ Tracks costs per language job for budgeting and billing                      │
-- └─────────────────────────────────────────────────────────────────────────────┘

CREATE TABLE CostTracking (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LanguageJobId UNIQUEIDENTIFIER NOT NULL,
    
    -- Stage Costs (USD)
    ScriptCostUsd DECIMAL(10,4) NOT NULL DEFAULT 0,
    TranslationCostUsd DECIMAL(10,4) NOT NULL DEFAULT 0,
    VoiceCostUsd DECIMAL(10,4) NOT NULL DEFAULT 0,
    VideoCostUsd DECIMAL(10,4) NOT NULL DEFAULT 0,
    StorageCostUsd DECIMAL(10,4) NOT NULL DEFAULT 0,
    OtherCostUsd DECIMAL(10,4) NOT NULL DEFAULT 0,
    
    -- Totals
    TotalEstimatedUsd DECIMAL(10,4) NOT NULL DEFAULT 0,
    TotalActualUsd DECIMAL(10,4) NOT NULL DEFAULT 0,
    
    -- Usage Metrics
    TokensConsumed INT NOT NULL DEFAULT 0,
    CharactersTranslated INT NOT NULL DEFAULT 0,
    VoiceCharactersSynthesized INT NOT NULL DEFAULT 0,
    VideoDurationGenerated FLOAT NOT NULL DEFAULT 0,
    
    -- Retry Costs
    RetryCostUsd DECIMAL(10,4) NOT NULL DEFAULT 0,
    RetryAttempts INT NOT NULL DEFAULT 0,
    
    -- Timestamps
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    
    CONSTRAINT FK_CostTracking_LanguageJobs FOREIGN KEY (LanguageJobId) REFERENCES LanguageJobs(Id) ON DELETE CASCADE
);

-- Indexes for CostTracking
CREATE INDEX IX_CostTracking_LanguageJobId ON CostTracking(LanguageJobId);

-- ┌─────────────────────────────────────────────────────────────────────────────┐
-- │ TABLE 7: ProvenanceEntries (CRITICAL FOR YOUTUBE COMPLIANCE)                │
-- │ Tracks ALL human involvement - MANDATORY for AI content compliance           │
-- └─────────────────────────────────────────────────────────────────────────────┘

CREATE TABLE ProvenanceEntries (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    JobId UNIQUEIDENTIFIER NOT NULL,
    LanguageJobId UNIQUEIDENTIFIER NULL,
    
    -- Identification
    LanguageCode NVARCHAR(10) NULL,
    Stage NVARCHAR(50) NOT NULL,
    
    -- Action Details
    Action NVARCHAR(100) NOT NULL,
    Description NVARCHAR(1000) NULL,
    Notes NVARCHAR(MAX) NULL,
    
    -- Change Tracking
    FieldModified NVARCHAR(100) NULL,
    BeforeValue NVARCHAR(MAX) NULL,
    AfterValue NVARCHAR(MAX) NULL,
    DiffJson NVARCHAR(MAX) NULL,
    
    -- Human Involvement Metrics
    UserId NVARCHAR(100) NULL,
    UserName NVARCHAR(200) NULL,
    TimeSpentSeconds INT NULL,
    IpAddress NVARCHAR(50) NULL,
    UserAgent NVARCHAR(500) NULL,
    
    -- Verification
    IsVerified BIT NOT NULL DEFAULT 0,
    SignatureHash NVARCHAR(256) NULL,
    RelatedProvenanceId UNIQUEIDENTIFIER NULL,
    
    -- Timestamps
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    
    CONSTRAINT FK_ProvenanceEntries_Jobs FOREIGN KEY (JobId) REFERENCES Jobs(Id) ON DELETE CASCADE,
    CONSTRAINT FK_ProvenanceEntries_LanguageJobs FOREIGN KEY (LanguageJobId) REFERENCES LanguageJobs(Id) ON DELETE NO ACTION
);

-- Indexes for ProvenanceEntries
CREATE INDEX IX_ProvenanceEntries_JobId ON ProvenanceEntries(JobId);
CREATE INDEX IX_ProvenanceEntries_LanguageJobId ON ProvenanceEntries(LanguageJobId);
CREATE INDEX IX_ProvenanceEntries_Action ON ProvenanceEntries(Action);
CREATE INDEX IX_ProvenanceEntries_CreatedAt ON ProvenanceEntries(CreatedAt DESC);
CREATE INDEX IX_ProvenanceEntries_JobId_Action ON ProvenanceEntries(JobId, Action);

-- ┌─────────────────────────────────────────────────────────────────────────────┐
-- │ TABLE 8: ReviewResults (AI REVIEW RESULTS)                                  │
-- │ Stores AI policy review results for content approval                         │
-- └─────────────────────────────────────────────────────────────────────────────┘

CREATE TABLE ReviewResults (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LanguageJobId UNIQUEIDENTIFIER NOT NULL,
    
    -- Review Results (0=Pending, 1=Passed, 2=Warning, 3=Error)
    OverallResult INT NOT NULL DEFAULT 0,
    TotalChecks INT NOT NULL DEFAULT 0,
    PassedChecks INT NOT NULL DEFAULT 0,
    WarningChecks INT NOT NULL DEFAULT 0,
    ErrorChecks INT NOT NULL DEFAULT 0,
    UnresolvedIssues INT NOT NULL DEFAULT 0,
    
    -- Individual Checks (JSON)
    TitleReviewJson NVARCHAR(MAX) NULL,
    DescriptionReviewJson NVARCHAR(MAX) NULL,
    NarrationReviewJson NVARCHAR(MAX) NULL,
    TagsReviewJson NVARCHAR(MAX) NULL,
    ReviewItemsJson NVARCHAR(MAX) NULL,
    
    -- Policy Checks
    YouTubePolicyPassed BIT NOT NULL DEFAULT 0,
    ContentSafetyPassed BIT NOT NULL DEFAULT 0,
    CopyrightCheckPassed BIT NOT NULL DEFAULT 0,
    PolicyViolationsJson NVARCHAR(MAX) NULL,
    
    -- Approval Status
    IsApprovedForUpload BIT NOT NULL DEFAULT 0,
    ApprovedBy NVARCHAR(100) NULL,
    ApprovedAt DATETIME2 NULL,
    RejectionReason NVARCHAR(1000) NULL,
    
    -- Timestamps
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    
    CONSTRAINT FK_ReviewResults_LanguageJobs FOREIGN KEY (LanguageJobId) REFERENCES LanguageJobs(Id) ON DELETE CASCADE
);

-- Indexes for ReviewResults
CREATE INDEX IX_ReviewResults_LanguageJobId ON ReviewResults(LanguageJobId);
CREATE INDEX IX_ReviewResults_OverallResult ON ReviewResults(OverallResult);
CREATE INDEX IX_ReviewResults_IsApprovedForUpload ON ReviewResults(IsApprovedForUpload);

-- ══════════════════════════════════════════════════════════════════════════════
-- VIEWS FOR COMMON QUERIES
-- ══════════════════════════════════════════════════════════════════════════════

-- View: Job Pipeline Status Summary
CREATE VIEW vw_JobPipelineStatus AS
SELECT 
    j.Id AS JobId,
    j.Topic,
    j.Status AS JobStatus,
    COUNT(lj.Id) AS TotalLanguages,
    SUM(CASE WHEN lj.UploadStatus = 2 THEN 1 ELSE 0 END) AS CompletedLanguages,
    SUM(CASE WHEN lj.ScriptStatus = 3 OR lj.TranslationStatus = 3 OR lj.VoiceStatus = 3 OR lj.VideoStatus = 3 THEN 1 ELSE 0 END) AS FailedLanguages,
    SUM(lj.TotalRetryCount) AS TotalRetries,
    SUM(ct.TotalActualUsd) AS TotalCostUsd
FROM Jobs j
LEFT JOIN LanguageJobs lj ON j.Id = lj.JobId
LEFT JOIN CostTracking ct ON lj.Id = ct.LanguageJobId
GROUP BY j.Id, j.Topic, j.Status;

-- View: Pending Retries
CREATE VIEW vw_PendingRetries AS
SELECT 
    lj.Id AS LanguageJobId,
    lj.JobId,
    lj.LanguageCode,
    lj.CurrentRetryStage,
    lj.CurrentStageRetryCount,
    lj.MaxRetriesPerStage,
    lj.NextRetryAt,
    lj.LastErrorCode,
    lj.LastErrorMessage
FROM LanguageJobs lj
WHERE lj.NextRetryAt IS NOT NULL 
  AND lj.NextRetryAt <= SYSUTCDATETIME()
  AND lj.CurrentStageRetryCount < lj.MaxRetriesPerStage;

-- View: Human Actions Summary (for YouTube compliance reports)
CREATE VIEW vw_HumanActionsSummary AS
SELECT 
    p.JobId,
    COUNT(*) AS TotalActions,
    SUM(p.TimeSpentSeconds) AS TotalTimeSpentSeconds,
    COUNT(DISTINCT p.UserId) AS UniqueReviewers,
    MIN(p.CreatedAt) AS FirstActionAt,
    MAX(p.CreatedAt) AS LastActionAt
FROM ProvenanceEntries p
WHERE p.Action NOT LIKE '%GENERATED%'  -- Exclude AI-generated entries
GROUP BY p.JobId;

-- ══════════════════════════════════════════════════════════════════════════════
-- STORED PROCEDURES
-- ══════════════════════════════════════════════════════════════════════════════

-- Procedure: Create Language Jobs for a new Job
CREATE PROCEDURE sp_CreateLanguageJobs
    @JobId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    
    -- Insert 11 language jobs (0-10 for Language enum)
    INSERT INTO LanguageJobs (Id, JobId, Language, LanguageCode, CreatedAt, UpdatedAt)
    VALUES
        (NEWID(), @JobId, 0, 'en', SYSUTCDATETIME(), SYSUTCDATETIME()),
        (NEWID(), @JobId, 1, 'hi', SYSUTCDATETIME(), SYSUTCDATETIME()),
        (NEWID(), @JobId, 2, 'te', SYSUTCDATETIME(), SYSUTCDATETIME()),
        (NEWID(), @JobId, 3, 'ta', SYSUTCDATETIME(), SYSUTCDATETIME()),
        (NEWID(), @JobId, 4, 'kn', SYSUTCDATETIME(), SYSUTCDATETIME()),
        (NEWID(), @JobId, 5, 'ml', SYSUTCDATETIME(), SYSUTCDATETIME()),
        (NEWID(), @JobId, 6, 'bn', SYSUTCDATETIME(), SYSUTCDATETIME()),
        (NEWID(), @JobId, 7, 'mr', SYSUTCDATETIME(), SYSUTCDATETIME()),
        (NEWID(), @JobId, 8, 'gu', SYSUTCDATETIME(), SYSUTCDATETIME()),
        (NEWID(), @JobId, 9, 'pa', SYSUTCDATETIME(), SYSUTCDATETIME()),
        (NEWID(), @JobId, 10, 'or', SYSUTCDATETIME(), SYSUTCDATETIME());
    
    -- Initialize cost tracking for each language job
    INSERT INTO CostTracking (Id, LanguageJobId, CreatedAt, UpdatedAt)
    SELECT NEWID(), Id, SYSUTCDATETIME(), SYSUTCDATETIME()
    FROM LanguageJobs
    WHERE JobId = @JobId;
END;
GO

-- Procedure: Record Stage Execution
CREATE PROCEDURE sp_RecordStageExecution
    @LanguageJobId UNIQUEIDENTIFIER,
    @Stage NVARCHAR(50),
    @Status INT,
    @ServiceName NVARCHAR(100) = NULL,
    @ErrorCode NVARCHAR(50) = NULL,
    @ErrorMessage NVARCHAR(2000) = NULL,
    @CostUsd DECIMAL(10,4) = NULL,
    @IsRetry BIT = 0
AS
BEGIN
    SET NOCOUNT ON;
    
    DECLARE @AttemptNumber INT;
    
    -- Get next attempt number
    SELECT @AttemptNumber = ISNULL(MAX(AttemptNumber), 0) + 1
    FROM StageExecutions
    WHERE LanguageJobId = @LanguageJobId AND Stage = @Stage;
    
    -- Insert execution record
    INSERT INTO StageExecutions (
        Id, LanguageJobId, Stage, AttemptNumber, Status, 
        ServiceName, ErrorCode, ErrorMessage, CostUsd, IsRetry,
        StartedAt
    )
    VALUES (
        NEWID(), @LanguageJobId, @Stage, @AttemptNumber, @Status,
        @ServiceName, @ErrorCode, @ErrorMessage, @CostUsd, @IsRetry,
        SYSUTCDATETIME()
    );
END;
GO

-- Procedure: Update Language Job Stage Status
CREATE PROCEDURE sp_UpdateStageStatus
    @LanguageJobId UNIQUEIDENTIFIER,
    @Stage NVARCHAR(50),
    @Status INT,
    @ErrorCode NVARCHAR(50) = NULL,
    @ErrorMessage NVARCHAR(2000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    
    UPDATE LanguageJobs
    SET 
        ScriptStatus = CASE WHEN @Stage = 'Script' THEN @Status ELSE ScriptStatus END,
        TranslationStatus = CASE WHEN @Stage = 'Translation' THEN @Status ELSE TranslationStatus END,
        VoiceStatus = CASE WHEN @Stage = 'Voice' THEN @Status ELSE VoiceStatus END,
        VideoStatus = CASE WHEN @Stage = 'Video' THEN @Status ELSE VideoStatus END,
        ReviewStatus = CASE WHEN @Stage = 'Review' THEN @Status ELSE ReviewStatus END,
        UploadStatus = CASE WHEN @Stage = 'Upload' THEN @Status ELSE UploadStatus END,
        LastErrorCode = @ErrorCode,
        LastErrorMessage = @ErrorMessage,
        UpdatedAt = SYSUTCDATETIME()
    WHERE Id = @LanguageJobId;
END;
GO

-- ══════════════════════════════════════════════════════════════════════════════
-- TRIGGERS
-- ══════════════════════════════════════════════════════════════════════════════

-- Trigger: Auto-update UpdatedAt timestamp
CREATE TRIGGER tr_LanguageJobs_UpdatedAt
ON LanguageJobs
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE LanguageJobs
    SET UpdatedAt = SYSUTCDATETIME()
    WHERE Id IN (SELECT Id FROM inserted);
END;
GO

PRINT 'Migration completed successfully!';
PRINT 'Tables created: LanguageJobs, StageExecutions, ScriptVersions, TranslationVersions, LanguageJobOutputs, CostTracking, ProvenanceEntries, ReviewResults';
PRINT 'Views created: vw_JobPipelineStatus, vw_PendingRetries, vw_HumanActionsSummary';
PRINT 'Procedures created: sp_CreateLanguageJobs, sp_RecordStageExecution, sp_UpdateStageStatus';
