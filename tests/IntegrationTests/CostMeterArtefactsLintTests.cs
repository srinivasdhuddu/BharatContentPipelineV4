// COST artefacts lint test — shape lock for the cold-start producer-side cost meter.
// Sister of FeedbackArtefactsLintTests. Verifies (a) every required file ships, (b) the
// pricing table converts units → USD via the Defaults map, (c) the ledger is idempotent
// on EventId and aggregates per-job, (d) the meter emits the bus event exactly once on
// first insert, (e) caller-supplied amount overrides the pricing table, (f) MessageCatalog
// has the COST row on the cost exchange.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Cost.V1;
using SharedLibrary.Contracts._Catalog;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;
using SharedLibrary.Intelligence.Cost;
using Xunit;

namespace IntegrationTests;

public class CostMeterArtefactsLintTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    [Theory]
    [InlineData("src/SharedLibrary/Contracts/Cost/V1/CostContracts.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Cost/ICostMeter.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Cost/StaticPricingTable.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Cost/InMemoryCostLedger.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Cost/MeasuringCostMeter.cs")]
    public void RequiredFile_Exists(string relativePath)
    {
        var full = Path.Combine(RepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(full), $"Required COST file missing: {relativePath}");
    }

    [Fact]
    public void StaticPricingTable_PricesAoaiTokens()
    {
        var table = new StaticPricingTable();
        Assert.True(table.HasPriceFor(CostCategory.Script, "tokens"));
        // 1845 tokens × $0.000030/token = $0.05535
        var price = table.Price(CostCategory.Script, "tokens", 1845);
        Assert.Equal(0.05535m, price);
    }

    [Fact]
    public void StaticPricingTable_ReturnsZeroForUnknownPair()
    {
        var table = new StaticPricingTable();
        Assert.False(table.HasPriceFor(CostCategory.Script, "blueberries"));
        Assert.Equal(0m, table.Price(CostCategory.Script, "blueberries", 1000));
    }

    [Fact]
    public async Task Ledger_IsIdempotentOnEventId()
    {
        var ledger = new InMemoryCostLedger();
        var evt = MakeEvt();

        var first = await ledger.AppendAsync(evt);
        var second = await ledger.AppendAsync(evt);

        Assert.True(first);
        Assert.False(second);

        var rows = await ledger.ListByJobAsync(evt.JobId);
        Assert.Single(rows);
    }

    [Fact]
    public async Task Ledger_AggregatesPerJobByCategoryAndLanguage()
    {
        var ledger = new InMemoryCostLedger();
        var jobId = Guid.NewGuid();
        await ledger.AppendAsync(MakeEvt(jobId, CostCategory.Script,      Language.English, 0.10m));
        await ledger.AppendAsync(MakeEvt(jobId, CostCategory.Voice,       Language.English, 0.05m, isRetry: true));
        await ledger.AppendAsync(MakeEvt(jobId, CostCategory.Translation, Language.Hindi,   0.08m));

        var agg = await ledger.GetAggregateAsync(jobId);
        Assert.NotNull(agg);
        Assert.Equal(3, agg!.TotalEvents);
        Assert.Equal(0.23m, agg.TotalUsd);
        Assert.Equal(0.05m, agg.RetryUsd);
        Assert.Equal(0.10m, agg.ByCategory[CostCategory.Script]);
        Assert.Equal(0.05m, agg.ByCategory[CostCategory.Voice]);
        Assert.Equal(0.08m, agg.ByCategory[CostCategory.Translation]);
        Assert.Equal(0.15m, agg.ByLanguage[Language.English]);
        Assert.Equal(0.08m, agg.ByLanguage[Language.Hindi]);
    }

    [Fact]
    public async Task Meter_PricesViaTableWhenAmountUsdNull()
    {
        var meter = new MeasuringCostMeter(new InMemoryCostLedger(), new StaticPricingTable());
        var jobId = Guid.NewGuid();
        var agg = await meter.RecordAsync(
            eventId: Guid.NewGuid(),
            jobId: jobId,
            language: Language.English,
            stage: PipelineStage.Script,
            category: CostCategory.Script,
            serviceName: "ScriptService",
            operation: "aoai.chat",
            units: 1000,
            unitType: "tokens",
            amountUsd: null);  // ← table should fill in

        Assert.NotNull(agg);
        Assert.Equal(0.030m, agg!.TotalUsd);  // 1000 × $0.000030
    }

    [Fact]
    public async Task Meter_CallerSuppliedAmountOverridesPricingTable()
    {
        var meter = new MeasuringCostMeter(new InMemoryCostLedger(), new StaticPricingTable());
        var jobId = Guid.NewGuid();
        var agg = await meter.RecordAsync(
            eventId: Guid.NewGuid(),
            jobId: jobId,
            language: Language.English,
            stage: PipelineStage.Script,
            category: CostCategory.Script,
            serviceName: "ScriptService",
            operation: "aoai.chat",
            units: 1000,
            unitType: "tokens",
            amountUsd: 0.99m);  // ← exact upstream-API figure

        Assert.NotNull(agg);
        Assert.Equal(0.99m, agg!.TotalUsd);
    }

    [Fact]
    public async Task Meter_EmitsBusEventExactlyOnce_OnFirstInsert()
    {
        var emits = new List<CostMeterRecordedEvent>();
        Func<CostMeterRecordedEvent, CancellationToken, Task> emit = (e, _) =>
        {
            emits.Add(e); return Task.CompletedTask;
        };
        var meter = new MeasuringCostMeter(new InMemoryCostLedger(), new StaticPricingTable(), emit);
        var eventId = Guid.NewGuid();
        var jobId = Guid.NewGuid();

        var first = await meter.RecordAsync(eventId, jobId, Language.English, PipelineStage.Voice,
            CostCategory.Voice, "VoiceService", "tts.azure", 5000, "characters");
        var dup = await meter.RecordAsync(eventId, jobId, Language.English, PipelineStage.Voice,
            CostCategory.Voice, "VoiceService", "tts.azure", 5000, "characters");

        Assert.NotNull(first);
        Assert.Null(dup);
        Assert.Single(emits);
        Assert.Equal(eventId, emits[0].EventId);
        Assert.Equal("VoiceService", emits[0].ServiceName);
    }

    [Fact]
    public void MessageCatalog_HasCostMeterRecordedEntry()
    {
        var entry = MessageCatalog.Entries.FirstOrDefault(e => e.Payload == typeof(CostMeterRecordedEvent));
        Assert.NotNull(entry);
        Assert.Equal("cost.meter.recorded", entry!.RoutingKey);
        Assert.Equal("cost", entry.Exchange);
        Assert.Contains("OrchestratorService", entry.Consumers);
    }

    [Fact]
    public void MessageCatalog_CostExchange_IsDeclared()
    {
        Assert.Equal("cost", MessageCatalog.Exchanges.Cost);
    }

    // ─── helpers ───────────────────────────────────────────────────────────

    private static CostEvent MakeEvt(
        Guid? jobId = null,
        CostCategory category = CostCategory.Script,
        Language language = Language.English,
        decimal amountUsd = 0.10m,
        bool isRetry = false) => new(
            EventId: Guid.NewGuid(),
            JobId: jobId ?? Guid.NewGuid(),
            Language: language,
            Stage: PipelineStage.Script,
            Category: category,
            ServiceName: "ScriptService",
            Operation: "aoai.chat",
            Units: 1000,
            UnitType: "tokens",
            AmountUsd: amountUsd,
            IsRetry: isRetry,
            CreatedAtUtc: DateTime.UtcNow);
}
