// RQ.7 — Lint tests asserting the orchestrator render-queue consumer is wired correctly.
// File-grep style (no OrchestratorService project reference) — sister of CostBridgeWiringLintTests.

using System.IO;
using Xunit;

namespace IntegrationTests;

public class RenderQueueConsumerWiringLintTests
{
    private static string RepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "BharatContentPipelineV3.slnx")))
            dir = Path.GetDirectoryName(dir);
        return dir ?? throw new DirectoryNotFoundException("Could not locate workspace root.");
    }

    [Fact]
    public void RenderReadyEventHandler_FileExists_AndDeclaresWireConstants()
    {
        var path = Path.Combine(RepoRoot(), "src", "OrchestratorService", "MessageHandlers", "Render", "RenderReadyEventHandler.cs");
        Assert.True(File.Exists(path), $"Expected handler file at {path}");
        var text = File.ReadAllText(path);
        Assert.Contains("IMessageHandler<RenderReadyEvent>", text);
        Assert.Contains("IJobStatusProjector", text);
        Assert.Contains("StageStatus.Completed", text);
        Assert.Contains("ProjectAsync", text);
        Assert.Contains("\"render\"", text);
        Assert.Contains("\"render.batch.ready\"", text);
    }

    [Fact]
    public void RenderBatchFailedEventHandler_FileExists_AndDeclaresWireConstants()
    {
        var path = Path.Combine(RepoRoot(), "src", "OrchestratorService", "MessageHandlers", "Render", "RenderBatchFailedEventHandler.cs");
        Assert.True(File.Exists(path), $"Expected handler file at {path}");
        var text = File.ReadAllText(path);
        Assert.Contains("IMessageHandler<RenderBatchFailedEvent>", text);
        Assert.Contains("StageStatus.Failed", text);
        Assert.Contains("TryParseLanguage", text);
        Assert.Contains("ProjectAsync", text);
        Assert.Contains("\"render\"", text);
        Assert.Contains("\"render.batch.failed\"", text);
        Assert.Contains("Enum.TryParse<Language>", text);
        Assert.Contains("ignoreCase: true", text);
    }

    [Fact]
    public void RenderHandlers_AreIdempotent_NeverTrampleTerminalStatus()
    {
        var readyPath = Path.Combine(RepoRoot(), "src", "OrchestratorService", "MessageHandlers", "Render", "RenderReadyEventHandler.cs");
        var ready = File.ReadAllText(readyPath);
        Assert.Contains("VideoStatus == StageStatus.Failed", ready);
        Assert.Contains("VideoStatus == StageStatus.Completed", ready);

        var failedPath = Path.Combine(RepoRoot(), "src", "OrchestratorService", "MessageHandlers", "Render", "RenderBatchFailedEventHandler.cs");
        var failed = File.ReadAllText(failedPath);
        Assert.Contains("VideoStatus == StageStatus.Failed", failed);
    }

    [Fact]
    public void OrchestratorProgram_DeclaresRenderQueueConsumerBlock()
    {
        var path = Path.Combine(RepoRoot(), "src", "OrchestratorService", "Program.cs");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("RQ.7", text);
        Assert.Contains("AddBharatMessageBus", text);
        Assert.Contains("AddMessageHandler<RenderReadyEvent, RenderReadyEventHandler>", text);
        Assert.Contains("AddMessageHandler<RenderBatchFailedEvent, RenderBatchFailedEventHandler>", text);
        Assert.Contains("RabbitMq", text);
        Assert.Contains("HostName", text);
    }
}
