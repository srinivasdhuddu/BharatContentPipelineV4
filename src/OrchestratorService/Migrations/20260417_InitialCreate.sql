-- ============================================================================
-- BharatContentPipelineV3 - SQL Server Database Schema
-- Initial Create Migration
-- ============================================================================

-- Drop existing tables if they exist (for clean setup)
IF OBJECT_ID('dbo.LanguageVariants', 'U') IS NOT NULL DROP TABLE dbo.LanguageVariants;
IF OBJECT_ID('dbo.Scripts', 'U') IS NOT NULL DROP TABLE dbo.Scripts;
IF OBJECT_ID('dbo.DashboardStats', 'U') IS NOT NULL DROP TABLE dbo.DashboardStats;
IF OBJECT_ID('dbo.ActivityLogs', 'U') IS NOT NULL DROP TABLE dbo.ActivityLogs;
IF OBJECT_ID('dbo.Jobs', 'U') IS NOT NULL DROP TABLE dbo.Jobs;
IF OBJECT_ID('dbo.MusicTracks', 'U') IS NOT NULL DROP TABLE dbo.MusicTracks;
IF OBJECT_ID('dbo.Characters', 'U') IS NOT NULL DROP TABLE dbo.Characters;
GO

-- ============================================================================
-- Table: Jobs (Pipeline Jobs)
-- ============================================================================
CREATE TABLE dbo.Jobs (
    Id                  UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    Topic               NVARCHAR(300) NOT NULL,
    Niche               INT NOT NULL DEFAULT 0,
    ToneStyle           NVARCHAR(500) NOT NULL DEFAULT 'Educational, engaging, respectful',
    Status              INT NOT NULL DEFAULT 0,
    ContentStatus       INT NOT NULL DEFAULT 0,
    ErrorMessage        NVARCHAR(MAX) NULL,
    CreatedAt           DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    UpdatedAt           DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    
    -- Stage outputs (stored as JSON)
    CharacterReferences NVARCHAR(MAX) NULL, -- JSON array of character references
    SceneImagesByVariant NVARCHAR(MAX) NULL, -- JSON dict of variant -> scene images
    DubbedVideoUrls     NVARCHAR(MAX) NULL, -- JSON dict of language -> video URL
    CurrentBGMTrackId   NVARCHAR(100) NULL,
    CurrentBGMUrl       NVARCHAR(500) NULL,
    
    -- Indexes
    INDEX IX_Jobs_Status (Status),
    INDEX IX_Jobs_CreatedAt (CreatedAt DESC),
    INDEX IX_Jobs_Niche (Niche)
);
GO

-- ============================================================================
-- Table: Scripts (Generated Scripts)
-- ============================================================================
CREATE TABLE dbo.Scripts (
    Id                  UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    JobId               UNIQUEIDENTIFIER NOT NULL UNIQUE,
    Title               NVARCHAR(200) NOT NULL,
    Description         NVARCHAR(MAX) NOT NULL,
    Tags                NVARCHAR(MAX) NOT NULL DEFAULT '', -- Comma-separated
    ThumbnailText       NVARCHAR(200) NOT NULL DEFAULT '',
    SEOKeywords         NVARCHAR(MAX) NOT NULL DEFAULT '', -- Comma-separated
    DurationEstimate    NVARCHAR(50) NOT NULL DEFAULT '',
    NarrationText       NVARCHAR(MAX) NOT NULL,
    CreatedAt           DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    
    CONSTRAINT FK_Scripts_Jobs FOREIGN KEY (JobId) 
        REFERENCES dbo.Jobs(Id) ON DELETE CASCADE,
    
    INDEX IX_Scripts_JobId (JobId)
);
GO

-- ============================================================================
-- Table: LanguageVariants (Per-language data for each job)
-- ============================================================================
CREATE TABLE dbo.LanguageVariants (
    Id                      UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    JobId                   UNIQUEIDENTIFIER NOT NULL,
    Language                INT NOT NULL, -- 0=English, 1=Hindi, 2=Telugu, etc.
    
    -- Translation
    TranslatedTitle         NVARCHAR(200) NOT NULL DEFAULT '',
    TranslatedDescription   NVARCHAR(MAX) NOT NULL DEFAULT '',
    TranslatedNarration     NVARCHAR(MAX) NOT NULL DEFAULT '',
    TranslatedTags          NVARCHAR(MAX) NOT NULL DEFAULT '', -- Comma-separated
    
    -- Voice (ElevenLabs)
    AudioFilePath           NVARCHAR(500) NULL,
    AudioUrl                NVARCHAR(500) NULL,
    
    -- Video (HeyGen / FFmpeg)
    VideoFilePath           NVARCHAR(500) NULL,
    VideoUrl                NVARCHAR(500) NULL,
    ThumbnailPath           NVARCHAR(500) NULL,
    AssignedVariant         INT NULL, -- Scene image variant (1 or 2)
    
    -- YouTube upload
    YouTubeVideoId          NVARCHAR(50) NULL,
    
    -- Status
    Status                  INT NOT NULL DEFAULT 0, -- LanguageVariantStatus enum
    ErrorMessage            NVARCHAR(MAX) NULL,
    UpdatedAt               DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    
    CONSTRAINT FK_LanguageVariants_Jobs FOREIGN KEY (JobId) 
        REFERENCES dbo.Jobs(Id) ON DELETE CASCADE,
    
    INDEX IX_LanguageVariants_JobId (JobId),
    INDEX IX_LanguageVariants_Status (Status),
    INDEX IX_LanguageVariants_Language (Language)
);
GO

-- ============================================================================
-- Table: MusicTracks (BGM Library)
-- ============================================================================
CREATE TABLE dbo.MusicTracks (
    Id                  UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    Name                NVARCHAR(200) NOT NULL,
    Artist              NVARCHAR(200) NULL,
    Duration            INT NOT NULL DEFAULT 0, -- Duration in seconds
    FilePath            NVARCHAR(500) NOT NULL,
    FileUrl             NVARCHAR(500) NULL,
    
    -- Categorization
    Mood                NVARCHAR(100) NOT NULL DEFAULT 'Neutral', -- Calm, Uplifting, Dramatic, etc.
    Genre               NVARCHAR(100) NOT NULL DEFAULT 'Instrumental', -- Instrumental, Classical, Folk, etc.
    CompatibleNiches    NVARCHAR(MAX) NULL, -- Comma-separated niche IDs
    
    -- Metadata
    BPM                 INT NULL,
    IsActive            BIT NOT NULL DEFAULT 1,
    CreatedAt           DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    
    INDEX IX_MusicTracks_Mood (Mood),
    INDEX IX_MusicTracks_Genre (Genre)
);
GO

-- ============================================================================
-- Table: Characters (Reusable character references)
-- ============================================================================
CREATE TABLE dbo.Characters (
    Id                  UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    Name                NVARCHAR(200) NOT NULL,
    Description         NVARCHAR(MAX) NULL,
    ReferenceImageUrl   NVARCHAR(500) NULL,
    LocalFilePath       NVARCHAR(500) NULL,
    
    -- Character traits for consistent generation
    VisualDescription   NVARCHAR(MAX) NULL, -- Detailed visual description for AI
    Tags                NVARCHAR(MAX) NULL, -- Comma-separated tags
    
    -- Usage tracking
    UsageCount          INT NOT NULL DEFAULT 0,
    IsActive            BIT NOT NULL DEFAULT 1,
    CreatedAt           DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    UpdatedAt           DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    
    INDEX IX_Characters_Name (Name)
);
GO

-- ============================================================================
-- Table: ActivityLogs (Audit trail and activity tracking)
-- ============================================================================
CREATE TABLE dbo.ActivityLogs (
    Id                  BIGINT IDENTITY(1,1) PRIMARY KEY,
    JobId               UNIQUEIDENTIFIER NULL,
    ActivityType        NVARCHAR(100) NOT NULL, -- JobCreated, ScriptGenerated, etc.
    Description         NVARCHAR(MAX) NOT NULL,
    Metadata            NVARCHAR(MAX) NULL, -- JSON for additional data
    CreatedAt           DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    
    INDEX IX_ActivityLogs_JobId (JobId),
    INDEX IX_ActivityLogs_CreatedAt (CreatedAt DESC),
    INDEX IX_ActivityLogs_ActivityType (ActivityType)
);
GO

-- ============================================================================
-- Table: DashboardStats (Cached statistics for dashboard)
-- ============================================================================
CREATE TABLE dbo.DashboardStats (
    Id                  INT PRIMARY KEY DEFAULT 1, -- Single row table
    TotalJobs           INT NOT NULL DEFAULT 0,
    PendingJobs         INT NOT NULL DEFAULT 0,
    ActiveJobs          INT NOT NULL DEFAULT 0,
    CompletedJobs       INT NOT NULL DEFAULT 0,
    FailedJobs          INT NOT NULL DEFAULT 0,
    AwaitingApproval    INT NOT NULL DEFAULT 0,
    TotalVideosPublished INT NOT NULL DEFAULT 0,
    SuccessRate         DECIMAL(5,2) NOT NULL DEFAULT 0,
    LastCalculatedAt    DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    
    -- Weekly activity (JSON arrays for charts)
    WeeklyScriptsCreated NVARCHAR(MAX) NULL, -- [Mon, Tue, Wed, Thu, Fri, Sat, Sun]
    WeeklyVideosPublished NVARCHAR(MAX) NULL, -- [Mon, Tue, Wed, Thu, Fri, Sat, Sun]
    
    -- Language breakdown
    VideosByLanguage    NVARCHAR(MAX) NULL -- JSON object {EN: 5, HI: 4, ...}
);
GO

-- ============================================================================
-- Stored Procedure: Calculate Dashboard Stats
-- ============================================================================
CREATE OR ALTER PROCEDURE dbo.sp_CalculateDashboardStats
AS
BEGIN
    SET NOCOUNT ON;
    
    DECLARE @TotalJobs INT, @PendingJobs INT, @ActiveJobs INT, @CompletedJobs INT, 
            @FailedJobs INT, @AwaitingApproval INT, @TotalVideos INT, @SuccessRate DECIMAL(5,2);
    
    -- Count jobs by status
    SELECT @TotalJobs = COUNT(*) FROM dbo.Jobs;
    SELECT @PendingJobs = COUNT(*) FROM dbo.Jobs WHERE Status = 0;
    SELECT @ActiveJobs = COUNT(*) FROM dbo.Jobs WHERE Status BETWEEN 1 AND 8;
    SELECT @CompletedJobs = COUNT(*) FROM dbo.Jobs WHERE Status = 13;
    SELECT @FailedJobs = COUNT(*) FROM dbo.Jobs WHERE Status = 14;
    SELECT @AwaitingApproval = COUNT(*) FROM dbo.Jobs WHERE Status = 9;
    
    -- Count total videos published
    SELECT @TotalVideos = COUNT(*) FROM dbo.LanguageVariants WHERE YouTubeVideoId IS NOT NULL;
    
    -- Calculate success rate (last 30 days)
    DECLARE @CompletedLast30 INT, @TotalLast30 INT;
    SELECT @CompletedLast30 = COUNT(*) FROM dbo.Jobs 
        WHERE Status = 13 AND CreatedAt >= DATEADD(DAY, -30, GETUTCDATE());
    SELECT @TotalLast30 = COUNT(*) FROM dbo.Jobs 
        WHERE Status IN (13, 14) AND CreatedAt >= DATEADD(DAY, -30, GETUTCDATE());
    
    SET @SuccessRate = CASE WHEN @TotalLast30 > 0 
        THEN CAST(@CompletedLast30 AS DECIMAL(5,2)) / @TotalLast30 * 100 
        ELSE 0 END;
    
    -- Upsert stats
    MERGE dbo.DashboardStats AS target
    USING (SELECT 1 AS Id) AS source
    ON target.Id = source.Id
    WHEN MATCHED THEN
        UPDATE SET 
            TotalJobs = @TotalJobs,
            PendingJobs = @PendingJobs,
            ActiveJobs = @ActiveJobs,
            CompletedJobs = @CompletedJobs,
            FailedJobs = @FailedJobs,
            AwaitingApproval = @AwaitingApproval,
            TotalVideosPublished = @TotalVideos,
            SuccessRate = @SuccessRate,
            LastCalculatedAt = GETUTCDATE()
    WHEN NOT MATCHED THEN
        INSERT (Id, TotalJobs, PendingJobs, ActiveJobs, CompletedJobs, FailedJobs, 
                AwaitingApproval, TotalVideosPublished, SuccessRate, LastCalculatedAt)
        VALUES (1, @TotalJobs, @PendingJobs, @ActiveJobs, @CompletedJobs, @FailedJobs,
                @AwaitingApproval, @TotalVideos, @SuccessRate, GETUTCDATE());
END;
GO

-- ============================================================================
-- Stored Procedure: Get Weekly Activity
-- ============================================================================
CREATE OR ALTER PROCEDURE dbo.sp_GetWeeklyActivity
AS
BEGIN
    SET NOCOUNT ON;
    
    -- Get jobs created per day of the week (last 7 days)
    SELECT 
        DATENAME(WEEKDAY, CreatedAt) AS DayName,
        COUNT(*) AS JobsCreated
    FROM dbo.Jobs
    WHERE CreatedAt >= DATEADD(DAY, -7, GETUTCDATE())
    GROUP BY DATENAME(WEEKDAY, CreatedAt), DATEPART(WEEKDAY, CreatedAt)
    ORDER BY DATEPART(WEEKDAY, CreatedAt);
    
    -- Get videos published per day of the week (last 7 days)
    SELECT 
        DATENAME(WEEKDAY, UpdatedAt) AS DayName,
        COUNT(*) AS VideosPublished
    FROM dbo.LanguageVariants
    WHERE YouTubeVideoId IS NOT NULL 
        AND UpdatedAt >= DATEADD(DAY, -7, GETUTCDATE())
    GROUP BY DATENAME(WEEKDAY, UpdatedAt), DATEPART(WEEKDAY, UpdatedAt)
    ORDER BY DATEPART(WEEKDAY, UpdatedAt);
END;
GO

-- ============================================================================
-- Stored Procedure: Log Activity
-- ============================================================================
CREATE OR ALTER PROCEDURE dbo.sp_LogActivity
    @JobId UNIQUEIDENTIFIER = NULL,
    @ActivityType NVARCHAR(100),
    @Description NVARCHAR(MAX),
    @Metadata NVARCHAR(MAX) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    
    INSERT INTO dbo.ActivityLogs (JobId, ActivityType, Description, Metadata, CreatedAt)
    VALUES (@JobId, @ActivityType, @Description, @Metadata, GETUTCDATE());
END;
GO

-- ============================================================================
-- Initialize Dashboard Stats
-- ============================================================================
INSERT INTO dbo.DashboardStats (Id) VALUES (1);
GO

PRINT 'BharatContentPipelineV3 database schema created successfully.';
GO
