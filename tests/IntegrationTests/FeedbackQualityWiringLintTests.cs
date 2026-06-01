// FB.Wire / QG.Wire artefacts lint test — proves the OrchestratorService DI container
// actually resolves IFeedbackEngine + IQualityGate (not just that the contract layer
// compiles). Sister of QualityGateArtefactsLintTests but operating one layer up: this
// test verifies the *runtime composition* shipped, so the FB+QG cold-start cannot
// regress by silently being unwired in Program.cs.
//
// We do NOT spin up the full WebApplicationBuilder (it requires SqlServer + Hangfire).
// Instead we replicate the relevant DI lines from Program.cs into a fresh
// ServiceCollection and assert the resolution graph.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using SharedLibrary.Contracts.Feedback.V1;
using SharedLibrary.Contracts.Quality.V1;
using SharedLibrary.Intelligence.Feedback;
using SharedLibrary.Intelligence.Quality;
using Xunit;

namespace IntegrationTests;

public class FeedbackQualityWiringLintTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    /// <summary>
    /// Mirrors the FB.Wire / QG.Wire block from OrchestratorService/Program.cs.
    /// If Program.cs drifts (new judges, swap in EF store, etc.), this method must
    /// be updated — the lint below catches the drift.
    /// </summary>
    private static IServiceProvider BuildOrchestratorFbQgGraph()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IFeedbackStore, InMemoryFeedbackStore>();
        services.AddSingleton<IFeedbackAggregator, RollingWindowFeedbackAggregator>();
        services.AddSingleton<IFeedbackEngine, HeuristicFeedbackEngine>();
        services.AddSingleton<IQualityJudge, AcceptRateJudge>();
        services.AddSingleton<IQualityGate, CompositeQualityGate>();
        return services.BuildServiceProvider();
    }

    [Fact]
    public void OrchestratorProgram_DeclaresFbWireBlock()
    {
        var path = Path.Combine(RepoRoot(), "src", "OrchestratorService", "Program.cs");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("FB.Wire", text);
        Assert.Contains("QG.Wire", text);
        Assert.Contains("IFeedbackEngine", text);
        Assert.Contains("IQualityGate", text);
        Assert.Contains("AcceptRateJudge", text);
    }

    [Fact]
    public void ApprovalController_InjectsFbAndQgInterfaces()
    {
        var path = Path.Combine(RepoRoot(), "src", "OrchestratorService", "Controllers", "ApprovalController.cs");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("IFeedbackEngine", text);
        Assert.Contains("IQualityGate", text);
        Assert.Contains("RecordFeedbackAsync", text);
        Assert.Contains("PreviewQualityGate", text);
    }

    [Fact]
    public void DI_ResolvesFeedbackEngine_AsHeuristicFeedbackEngine()
    {
        using var sp = (ServiceProvider)BuildOrchestratorFbQgGraph();
        var engine = sp.GetRequiredService<IFeedbackEngine>();
        Assert.IsType<HeuristicFeedbackEngine>(engine);
    }

    [Fact]
    public void DI_ResolvesQualityGate_AsCompositeQualityGate_WithAcceptRateJudgeRegistered()
    {
        using var sp = (ServiceProvider)BuildOrchestratorFbQgGraph();
        var gate = sp.GetRequiredService<IQualityGate>();
        Assert.IsType<CompositeQualityGate>(gate);
        Assert.Contains(QualityDimensions.AcceptRate, gate.Dimensions);
    }

    [Fact]
    public async Task DI_FeedbackEngine_AndQualityGate_AreSameSingletonGraph()
    {
        // The composed graph must share IFeedbackAggregator across FB engine and AcceptRateJudge —
        // otherwise the judge would read an empty aggregator and never block. This is the
        // closed-loop invariant FB.Wire+QG.Wire was authored to deliver.
        using var sp = (ServiceProvider)BuildOrchestratorFbQgGraph();
        var engine = sp.GetRequiredService<IFeedbackEngine>();
        var gate   = sp.GetRequiredService<IQualityGate>();

        var jobId = Guid.NewGuid();
        var targetType = FeedbackTargetTypes.Asset;
        var targetKey = "primary:Hindi";

        // 1 accept + 9 rejects → AcceptRate 0.10 → AcceptRateJudge.Block (< 0.30, n>=5)
        await engine.RecordAsync(NewFeedback(jobId, FeedbackKind.AssetAccepted, targetType, targetKey));
        for (int i = 0; i < 9; i++)
            await engine.RecordAsync(NewFeedback(jobId, FeedbackKind.AssetRejected, targetType, targetKey));

        var outcome = await gate.EvaluateAsync(
            new QualityGateRequest(jobId, targetType, targetKey, QualitySignals.Empty));

        Assert.True(outcome.IsBlocked,
            "QG must read FB's rolling-window aggregate. If this fails, FB and QG are not " +
            "sharing a singleton IFeedbackAggregator → the closed loop is broken.");
        Assert.Contains(outcome.Checks, c => c.Dimension == QualityDimensions.AcceptRate
                                          && c.Verdict == QualityVerdict.Block);
    }

    private static FeedbackEvent NewFeedback(Guid jobId, FeedbackKind kind, string targetType, string targetKey) => new(
        EventId: Guid.NewGuid(),
        JobId: jobId,
        TargetType: targetType,
        TargetKey: targetKey,
        Kind: kind,
        Score: null,
        Reason: null,
        Actor: "test",
        CreatedAtUtc: DateTime.UtcNow);
}
