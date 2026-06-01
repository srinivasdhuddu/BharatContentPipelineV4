-- ═══════════════════════════════════════════════════════════════════════════════
-- BharatContentPipelineV3.1 — Migration V3.1.2
-- Persist user-selected target video duration on the Job row so the Script stage
-- (and downstream word-count / max_tokens logic in ClaudeScriptService) actually
-- honors the duration chosen at job creation.
--
-- Before this migration: Jobs.DurationMinutes did not exist; ScriptStageExecutor
-- hard-coded 6 minutes when calling the Script Service, producing short scripts
-- regardless of the user's selection (observed on job 33c831cd-adbd-...).
--
-- Safe on existing v3.1.x databases: additive only, idempotent.
-- Applied automatically at OrchestratorService startup (Program.cs).
-- ═══════════════════════════════════════════════════════════════════════════════

IF COL_LENGTH('dbo.Jobs', 'DurationMinutes') IS NULL
BEGIN
    ALTER TABLE dbo.Jobs
    ADD DurationMinutes INT NOT NULL CONSTRAINT DF_Jobs_DurationMinutes DEFAULT(6);
END
GO
