// RQ.8 — Lint locks for the EF supersession of the render queue store + gate.
// Sister of RenderQueueProducerWiringLintTests (RQ.6) — file-grep style, no compile-time
// dep on CinematicRenderService.
//
// What this locks:
//   1. RqDbContext + RqEntities files exist with `rq` schema + 3 tables + unique index on Key.
//   2. EfRenderJobStore implements all 4 IRenderJobStore methods via IDbContextFactory.
//   3. SqlRenderReadinessGate does the atomic UPDATE WHERE Fired=0 dance for exactly-once.
//   4. Program.cs has the connection-string-aware switch (EF when set, in-memory otherwise)
//      AND the AddDbContextFactory<RqDbContext> registration.

using System;
using System.IO;
using Xunit;

namespace IntegrationTests;

public sealed class RenderQueueDurabilityWiringLintTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void RqDbContext_FileExists_AndDeclaresSchemaAndUniqueKeyIndex()
    {
        var dbCtxPath = Path.Combine(RepoRoot(), "src", "CinematicRenderService", "Data", "RqDbContext.cs");
        var entitiesPath = Path.Combine(RepoRoot(), "src", "CinematicRenderService", "Data", "RqEntities.cs");
        Assert.True(File.Exists(dbCtxPath), $"missing {dbCtxPath}");
        Assert.True(File.Exists(entitiesPath), $"missing {entitiesPath}");

        var dbCtx = File.ReadAllText(dbCtxPath);
        var entities = File.ReadAllText(entitiesPath);

        // Schema + 3 tables locked
        Assert.Contains("class RqDbContext", dbCtx);
        Assert.Contains("HasDefaultSchema", dbCtx);
        Assert.Contains("\"rq\"", dbCtx);
        Assert.Contains("RenderJobs", dbCtx);
        Assert.Contains("RenderJobOutcomes", dbCtx);
        Assert.Contains("RenderBatchOutbox", dbCtx);
        // Idempotency invariant: unique index on Key
        Assert.Contains("HasIndex(x => x.Key).IsUnique()", dbCtx);

        // Entities have the 3 row classes
        Assert.Contains("class RenderJobRow", entities);
        Assert.Contains("class RenderJobOutcomeRow", entities);
        Assert.Contains("class RenderBatchOutboxRow", entities);
        // Outbox has the durable Fired flag
        Assert.Contains("public bool Fired", entities);
        Assert.Contains("FiredAtUtc", entities);
    }

    [Fact]
    public void EfRenderJobStore_FileExists_AndUsesDbContextFactory()
    {
        var path = Path.Combine(RepoRoot(), "src", "CinematicRenderService", "Services", "RenderQueue", "EfRenderJobStore.cs");
        Assert.True(File.Exists(path), $"missing {path}");
        var text = File.ReadAllText(path);

        Assert.Contains("class EfRenderJobStore", text);
        // Singleton-friendly factory pattern (no scope coupling to BackgroundService)
        Assert.Contains("IDbContextFactory<RqDbContext>", text);
        // All 4 IRenderJobStore methods present
        Assert.Contains("InsertJobAsync", text);
        Assert.Contains("FindByKeyAsync", text);
        Assert.Contains("RecordOutcomeAsync", text);
        Assert.Contains("GetOutcomesForBatchAsync", text);
        // Idempotency by Key — unique-index race tolerance via DbUpdateException catch
        Assert.Contains("DbUpdateException", text);
        // Type-alias discipline (sister of RenderQueueWorker — parent-namespace shadow fix)
        Assert.Contains("RqJobStore = SharedLibrary.Intelligence.Render.IRenderJobStore", text);
    }

    [Fact]
    public void SqlRenderReadinessGate_FileExists_AndDoesAtomicFiredFlip()
    {
        var path = Path.Combine(RepoRoot(), "src", "CinematicRenderService", "Services", "RenderQueue", "SqlRenderReadinessGate.cs");
        Assert.True(File.Exists(path), $"missing {path}");
        var text = File.ReadAllText(path);

        Assert.Contains("class SqlRenderReadinessGate", text);
        Assert.Contains("IRenderReadinessGate", text);
        Assert.Contains("RegisterBatchAsync", text);
        Assert.Contains("RecordOutcomeAsync", text);
        // DeadLettered short-circuit (sister contract of in-process gate)
        Assert.Contains("RenderJobStatus.DeadLettered", text);
        // Atomic Fired flip — the exactly-once primitive across pod restarts
        Assert.Contains("ExecuteSqlInterpolated", text);
        Assert.Contains("[Fired] = 1", text);
        Assert.Contains("[Fired] = 0", text);
        // Distinct-by-Key dedupe — append-only outcomes table tolerates retry rows
        Assert.Contains("Distinct()", text);
    }

    [Fact]
    public void CinematicRenderService_Program_DeclaresEfSupersessionGate()
    {
        var path = Path.Combine(RepoRoot(), "src", "CinematicRenderService", "Program.cs");
        var text = File.ReadAllText(path);

        // RQ.8 marker + connection-string gate
        Assert.Contains("RQ.8", text);
        Assert.Contains("RenderQueueDb", text);
        // EF context factory wiring
        Assert.Contains("AddDbContextFactory<RqDbContext>", text);
        Assert.Contains("UseSqlServer", text);
        // Both branches present — EF path + in-memory fallback
        Assert.Contains("EfRenderJobStore", text);
        Assert.Contains("SqlRenderReadinessGate", text);
        Assert.Contains("InProcessRenderReadinessGate", text);
        Assert.Contains("RqInMemJobStore", text);
    }
}
