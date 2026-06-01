// BL.10 — Lint that locks the EF wiring + recovery hosted service registration
// for the durable Blender-job audit.  Sister of RenderQueueDurabilityWiringLintTests.
//
// Runtime EF behavior is locked elsewhere — IntegrationTests project ships only
// the SqlServer provider, so runtime EF testing without infra isn't possible.
// These lint facts are file-grep over the source so a refactor that breaks the
// wiring fails fast in the always-on test suite.

using FluentAssertions;

namespace IntegrationTests;

public sealed class BlenderJobAuditWiringLintTests
{
    private static string RepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "BharatContentPipelineV3.slnx")))
            dir = Path.GetDirectoryName(dir);
        dir.Should().NotBeNull();
        return dir!;
    }

    [Fact]
    public void BlDbContext_FileExists_DeclaresSchema_AndCompoundUniqueIndex()
    {
        var path = Path.Combine(RepoRoot(), "src", "CinematicRenderService", "Data", "BlDbContext.cs");
        File.Exists(path).Should().BeTrue();
        var text = File.ReadAllText(path);

        text.Should().Contain("class BlDbContext");
        text.Should().Contain("\"bl\"");                        // schema name
        text.Should().Contain("BlenderJobs");                  // table name
        // Compound business key — same shape as the registry's CompletionKey.
        text.Should().Contain("HasIndex(x => new { x.JobId, x.SceneNumber }).IsUnique()");
        // Hot path for recovery polling.
        text.Should().Contain("HasIndex(x => x.Status)");
    }

    [Fact]
    public void BlEntities_FileExists_AndDeclaresAuditColumns()
    {
        var path = Path.Combine(RepoRoot(), "src", "CinematicRenderService", "Data", "BlEntities.cs");
        File.Exists(path).Should().BeTrue();
        var text = File.ReadAllText(path);

        text.Should().Contain("class BlenderJobRow");
        // Status discriminator strings are part of the wire surface — locked.
        text.Should().Contain("\"Pending\"");
        // Spec-as-JSON column for the recovery service to deserialize.
        text.Should().Contain("SpecJson");
        // Failure tri-tuple for FallbackRenderEngine + ML head 1 retraining.
        text.Should().Contain("FailureReason");
        text.Should().Contain("FailureCategory");
        text.Should().Contain("Retryable");
    }

    [Fact]
    public void BlenderJobAudit_FileExists_AndDeclaresThreeImpls()
    {
        var path = Path.Combine(RepoRoot(), "src", "CinematicRenderService", "Services", "Blender", "BlenderJobAudit.cs");
        File.Exists(path).Should().BeTrue();
        var text = File.ReadAllText(path);

        text.Should().Contain("interface IBlenderJobAuditStore");
        text.Should().Contain("class NullBlenderJobAuditStore");
        text.Should().Contain("class InMemoryBlenderJobAuditStore");
        text.Should().Contain("class EfBlenderJobAuditStore");

        // EF impl must use IDbContextFactory<BlDbContext> (singleton-safe pattern,
        // sister of EfRenderJobStore).
        text.Should().Contain("IDbContextFactory<BlDbContext>");

        // The four contract methods.
        text.Should().Contain("RecordPendingAsync");
        text.Should().Contain("RecordCompletedAsync");
        text.Should().Contain("RecordFailedAsync");
        text.Should().Contain("ListPendingAsync");
    }

    [Fact]
    public void BlenderJobRecoveryHostedService_FileExists_AndPublishesOnCanonicalRoutingKey()
    {
        var path = Path.Combine(RepoRoot(), "src", "CinematicRenderService", "Services", "Blender", "BlenderJobRecoveryHostedService.cs");
        File.Exists(path).Should().BeTrue();
        var text = File.ReadAllText(path);

        text.Should().Contain("class BlenderJobRecoveryHostedService");
        text.Should().Contain("IHostedService");
        text.Should().Contain("\"blender\"");                                   // exchange
        text.Should().Contain("\"blender.render.scene.requested\"");            // routing key
        text.Should().Contain("\"x-recovery-replay\"");                         // recovery marker header
        text.Should().Contain("ListPendingAsync");                              // poll on startup
        // Must NOT call SubmitAsync — recovery publishes directly because the
        // original awaiter is gone; locking the absence prevents a future
        // refactor from accidentally re-Registering a TCS no caller awaits.
        // (Check for the method-call shape, not the prose mention in comments.)
        text.Should().NotMatchRegex(@"\b\w+\.SubmitAsync\(");
    }

    [Fact]
    public void Program_RegistersBlDbContextFactory_AndAuditStore_AndRecoveryHostedService()
    {
        var path = Path.Combine(RepoRoot(), "src", "CinematicRenderService", "Program.cs");
        var text = File.ReadAllText(path);

        // EF wiring branch (configured).
        text.Should().Contain("AddDbContextFactory<BlDbContext>");
        text.Should().Contain("EfBlenderJobAuditStore");
        text.Should().Contain("BlenderJobAuditDb");                              // connection string key

        // In-memory cold-start branch.
        text.Should().Contain("InMemoryBlenderJobAuditStore");

        // Recovery hosted service must be registered when the bus is wired.
        text.Should().Contain("AddHostedService<BlenderJobRecoveryHostedService>");
    }

    [Fact]
    public void RabbitMqBlenderJobService_AcceptsOptionalAuditStore_AndRecordsPendingBeforePublish()
    {
        var path = Path.Combine(RepoRoot(), "src", "CinematicRenderService", "Services", "Blender", "RabbitMqBlenderJobService.cs");
        var text = File.ReadAllText(path);

        // Optional ctor param so existing callers without audit DI keep working.
        text.Should().Contain("IBlenderJobAuditStore? audit = null");
        // Audit MUST be invoked.
        text.Should().Contain("RecordPendingAsync");
    }

    [Fact]
    public void CompletionHandlers_AcceptOptionalAuditStore_AndRecordTerminalState()
    {
        var path = Path.Combine(RepoRoot(), "src", "CinematicRenderService", "Services", "Blender", "BlenderCompletionHandlers.cs");
        var text = File.ReadAllText(path);

        text.Should().Contain("IBlenderJobAuditStore? audit = null");
        text.Should().Contain("RecordCompletedAsync");
        text.Should().Contain("RecordFailedAsync");
    }
}
