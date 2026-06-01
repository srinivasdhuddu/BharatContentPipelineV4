// COST.Bridge wiring lint test — proves the producer→Orchestrator HTTP-as-bus
// pipeline is wired end-to-end (sister of FeedbackQualityWiringLintTests).
//
// Layers asserted:
//   1. Server side: SharedLibrary.HttpClients.CostMeterHttpForwarder + OrchestratorService.Controllers.CostController exist.
//   2. Producer side: ScriptService/Program.cs declares the COST.Bridge DI block.
//   3. Instrumentation: OpenAIScriptService injects ICostMeter and calls RecordAsync.
//   4. Wire-protocol constants stay locked (ClientName + Endpoint).
//   5. DI graph mirroring the producer side resolves ICostMeter as MeasuringCostMeter.
using System;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using SharedLibrary.HttpClients;
using SharedLibrary.Intelligence.Cost;
using Xunit;

namespace IntegrationTests;

public class CostBridgeWiringLintTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    [Fact]
    public void ServerSide_ForwarderAndControllerFilesExist()
    {
        var fwd = Path.Combine(RepoRoot(), "src", "SharedLibrary", "HttpClients", "CostMeterHttpForwarder.cs");
        var ctl = Path.Combine(RepoRoot(), "src", "OrchestratorService", "Controllers", "CostController.cs");
        Assert.True(File.Exists(fwd), $"missing: {fwd}");
        Assert.True(File.Exists(ctl), $"missing: {ctl}");

        var ctlText = File.ReadAllText(ctl);
        Assert.Contains("[HttpPost(\"events\")]", ctlText);
        Assert.Contains("ICostTrackingService", ctlText);
        Assert.Contains("LanguageJobs", ctlText);
        Assert.Contains("language_job_not_found", ctlText);
    }

    [Fact]
    public void WireProtocol_ConstantsAreLocked()
    {
        // These two strings are the contract between every producer and the Orchestrator.
        // Changing either is a breaking-protocol event and demands a coordinated rollout.
        Assert.Equal("OrchestratorCostBridge", CostMeterHttpForwarder.ClientName);
        Assert.Equal("/api/cost/events", CostMeterHttpForwarder.Endpoint);
    }

    [Fact]
    public void ScriptService_Program_DeclaresCostBridgeBlock()
    {
        var path = Path.Combine(RepoRoot(), "src", "ScriptService", "Program.cs");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("COST.Bridge", text);
        Assert.Contains("IPricingTable", text);
        Assert.Contains("StaticPricingTable", text);
        Assert.Contains("ICostLedger", text);
        Assert.Contains("InMemoryCostLedger", text);
        Assert.Contains("MeasuringCostMeter", text);
        Assert.Contains("CostMeterHttpForwarder", text);
        Assert.Contains("CostMeterHttpForwarder.ClientName", text);
    }

    [Fact]
    public void OpenAIScriptService_InjectsCostMeter_AndCallsRecord()
    {
        var path = Path.Combine(RepoRoot(), "src", "ScriptService", "Services", "OpenAIScriptService.cs");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("ICostMeter", text);
        Assert.Contains("_meter.RecordAsync", text);
        Assert.Contains("CostUnits.Tokens", text);
        Assert.Contains("CostCategory.Script", text);
        Assert.Contains("PipelineStage.Script", text);
        Assert.Contains("\"aoai.chat\"", text);
        // The instrumentation MUST NOT crash the producer flow on meter failure.
        Assert.Contains("COST.Bridge: meter.RecordAsync failed", text);
    }

    [Fact]
    public void VoiceService_Program_DeclaresCostBridgeBlock()
    {
        var path = Path.Combine(RepoRoot(), "src", "VoiceService", "Program.cs");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("COST.Bridge", text);
        Assert.Contains("MeasuringCostMeter", text);
        Assert.Contains("CostMeterHttpForwarder", text);
    }

    [Fact]
    public void SarvamVoiceService_InjectsCostMeter_AndCallsRecord()
    {
        var path = Path.Combine(RepoRoot(), "src", "VoiceService", "Services", "SarvamVoiceService.cs");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("ICostMeter", text);
        Assert.Contains("_meter.RecordAsync", text);
        Assert.Contains("CostUnits.Characters", text);
        Assert.Contains("CostCategory.Voice", text);
        Assert.Contains("PipelineStage.Voice", text);
        Assert.Contains("\"sarvam.tts\"", text);
        Assert.Contains("COST.Bridge: meter.RecordAsync failed", text);
    }

    [Fact]
    public void TranslationService_Program_DeclaresCostBridgeBlock()
    {
        var path = Path.Combine(RepoRoot(), "src", "TranslationService", "Program.cs");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("COST.Bridge", text);
        Assert.Contains("MeasuringCostMeter", text);
        Assert.Contains("CostMeterHttpForwarder", text);
    }

    [Fact]
    public void AzureTranslationService_InjectsCostMeter_AndCallsRecord()
    {
        var path = Path.Combine(RepoRoot(), "src", "TranslationService", "Services", "AzureTranslationService.cs");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("ICostMeter", text);
        Assert.Contains("_meter.RecordAsync", text);
        Assert.Contains("CostUnits.Characters", text);
        Assert.Contains("CostCategory.Translation", text);
        Assert.Contains("PipelineStage.Translation", text);
        Assert.Contains("\"azure.translate\"", text);
        Assert.Contains("COST.Bridge: meter.RecordAsync failed", text);
        // Source-language guard: English source must NOT be billed (zero Azure spend).
        Assert.Contains("isSourceLanguage", text);
    }

    [Fact]
    public void AssetFactoryService_Program_DeclaresCostBridgeBlock()
    {
        var path = Path.Combine(RepoRoot(), "src", "AssetFactoryService", "Program.cs");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("COST.Bridge", text);
        Assert.Contains("MeasuringCostMeter", text);
        Assert.Contains("CostMeterHttpForwarder", text);
    }

    [Fact]
    public void GPTImageCharacterService_InjectsCostMeter_AndCallsRecord()
    {
        var path = Path.Combine(RepoRoot(), "src", "AssetFactoryService", "Services", "GPTImageCharacterService.cs");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("ICostMeter", text);
        Assert.Contains("_meter.RecordAsync", text);
        Assert.Contains("CostUnits.Images", text);
        Assert.Contains("CostCategory.Video", text);
        Assert.Contains("PipelineStage.Video", text);
        Assert.Contains("\"aoai.image.character\"", text);
        Assert.Contains("COST.Bridge: meter.RecordAsync failed", text);
    }

    [Fact]
    public void GPTImageSceneService_InjectsCostMeter_AndCallsRecord()
    {
        var path = Path.Combine(RepoRoot(), "src", "AssetFactoryService", "Services", "GPTImageSceneService.cs");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("ICostMeter", text);
        Assert.Contains("_meter.RecordAsync", text);
        Assert.Contains("CostUnits.Images", text);
        Assert.Contains("CostCategory.Video", text);
        Assert.Contains("PipelineStage.Video", text);
        Assert.Contains("\"aoai.image.scene\"", text);
        Assert.Contains("COST.Bridge: meter.RecordAsync failed", text);
    }

    [Fact]
    public void CinematicRenderService_Program_DeclaresCostBridgeBlock()
    {
        var path = Path.Combine(RepoRoot(), "src", "CinematicRenderService", "Program.cs");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("COST.Bridge", text);
        Assert.Contains("MeasuringCostMeter", text);
        Assert.Contains("CostMeterHttpForwarder", text);
    }

    [Fact]
    public void CinematicRenderer_InjectsCostMeter_AndCallsRecord()
    {
        var path = Path.Combine(RepoRoot(), "src", "CinematicRenderService", "Services", "CinematicRenderer.cs");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("ICostMeter", text);
        Assert.Contains("_meter.RecordAsync", text);
        Assert.Contains("CostUnits.RenderSeconds", text);
        Assert.Contains("CostCategory.Video", text);
        Assert.Contains("PipelineStage.Video", text);
        Assert.Contains("\"ffmpeg.render\"", text);
        Assert.Contains("COST.Bridge: meter.RecordAsync failed", text);
    }

    [Fact]
    public void DI_ResolvesCostMeter_AsMeasuringCostMeter_WithForwarder()
    {
        // Mirrors the ScriptService COST.Bridge DI block. If Program.cs drifts, update here.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpClient(); // registers IHttpClientFactory
        services.AddHttpClient(CostMeterHttpForwarder.ClientName, c =>
            c.BaseAddress = new Uri("http://orchestratorservice:8080"));
        services.AddSingleton<IPricingTable, StaticPricingTable>();
        services.AddSingleton<ICostLedger, InMemoryCostLedger>();
        services.AddSingleton<CostMeterHttpForwarder>();
        services.AddSingleton<ICostMeter>(sp => new MeasuringCostMeter(
            sp.GetRequiredService<ICostLedger>(),
            sp.GetRequiredService<IPricingTable>(),
            sp.GetRequiredService<CostMeterHttpForwarder>().ForwardAsync));

        using var sp = services.BuildServiceProvider();
        var meter = sp.GetRequiredService<ICostMeter>();
        Assert.IsType<MeasuringCostMeter>(meter);

        // Forwarder must be resolvable as a singleton (so all instrumented services share
        // the same HttpClient handler pool).
        var f1 = sp.GetRequiredService<CostMeterHttpForwarder>();
        var f2 = sp.GetRequiredService<CostMeterHttpForwarder>();
        Assert.Same(f1, f2);
    }
}
