// Cinema OS Phase X · KAN-25 (Story 6) — Phase Y honest fallback tests.
//
// Hard rule: PremiumCloud requests whose hardware is offline must NEVER
// silently downgrade. The orchestrator returns 202 Accepted with a
// queued payload AND writes an idempotent ledger entry that survives
// orchestrator restart.

using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OrchestratorService.Services.FirstMovie;
using SharedLibrary.FirstMovie;
using Xunit;

namespace IntegrationTests.FirstMovie;

public sealed class PhaseYTierGuardTests
{
    [Fact]
    public void Standard_PassesThrough_RegardlessOfEnv()
    {
        var guard = NewGuard(envOnline: false, endpoint: null);
        var d = guard.Evaluate(new FirstMovieRenderRequest(RenderTier: RenderTier.Standard));
        d.AllowProceed.Should().BeTrue();
        d.ShouldQueue.Should().BeFalse();
    }

    [Fact]
    public void NullTier_DefaultsToStandard_AndPasses()
    {
        var guard = NewGuard(envOnline: false, endpoint: null);
        var d = guard.Evaluate(new FirstMovieRenderRequest());
        d.AllowProceed.Should().BeTrue();
    }

    [Fact]
    public void PremiumLocal_PassesThrough_NoPhaseYDependency()
    {
        var guard = NewGuard(envOnline: false, endpoint: null);
        var d = guard.Evaluate(new FirstMovieRenderRequest(RenderTier: RenderTier.PremiumLocal));
        d.AllowProceed.Should().BeTrue();
        d.ShouldQueue.Should().BeFalse();
    }

    [Fact]
    public void PremiumCloud_QueuesHonestly_WhenHardwareOffline()
    {
        var guard = NewGuard(envOnline: false, endpoint: "https://cloudfarm.example/api");
        var d = guard.Evaluate(new FirstMovieRenderRequest(RenderTier: RenderTier.PremiumCloud));
        d.AllowProceed.Should().BeFalse();
        d.ShouldQueue.Should().BeTrue();
        d.Reason.Should().Be("phase-y-hardware-not-online");
        d.OperatorAction.Should().Contain("PHASE_Y_HARDWARE_ONLINE=true");
    }

    [Fact]
    public void PremiumCloud_QueuesHonestly_WhenEndpointMissing()
    {
        var guard = NewGuard(envOnline: true, endpoint: "");
        var d = guard.Evaluate(new FirstMovieRenderRequest(RenderTier: RenderTier.PremiumCloud));
        d.AllowProceed.Should().BeFalse();
        d.ShouldQueue.Should().BeTrue();
        d.Reason.Should().Be("phase-y-endpoint-not-configured");
        d.OperatorAction.Should().Contain("PhaseY:CloudFarm:Endpoint");
    }

    [Fact]
    public void PremiumCloud_AllowsProceed_WhenAllPrereqsMet()
    {
        var guard = NewGuard(envOnline: true, endpoint: "https://cloudfarm.example/api");
        var d = guard.Evaluate(new FirstMovieRenderRequest(RenderTier: RenderTier.PremiumCloud));
        d.AllowProceed.Should().BeTrue();
        d.ShouldQueue.Should().BeFalse();
        d.CloudFarmEndpoint.Should().Be("https://cloudfarm.example/api");
    }

    [Theory]
    [InlineData("true")] [InlineData("TRUE")] [InlineData("1")] [InlineData(" true ")]
    public void EnvVar_ParsesTruthyVariants(string raw)
    {
        var guard = NewGuard(envOnline: null, endpoint: "https://x", envRaw: raw);
        var d = guard.Evaluate(new FirstMovieRenderRequest(RenderTier: RenderTier.PremiumCloud));
        d.AllowProceed.Should().BeTrue();
    }

    [Theory]
    [InlineData("false")] [InlineData("0")] [InlineData("")] [InlineData(null)]
    public void EnvVar_ParsesFalsyVariants(string? raw)
    {
        var guard = NewGuard(envOnline: null, endpoint: "https://x", envRaw: raw);
        var d = guard.Evaluate(new FirstMovieRenderRequest(RenderTier: RenderTier.PremiumCloud));
        d.AllowProceed.Should().BeFalse();
        d.Reason.Should().Be("phase-y-hardware-not-online");
    }

    private static PhaseYTierGuard NewGuard(bool? envOnline, string? endpoint, string? envRaw = null)
    {
        var configValues = new Dictionary<string, string?>();
        if (endpoint is not null) configValues[PhaseYTierGuard.ConfigKey] = endpoint;
        var config = new ConfigurationBuilder().AddInMemoryCollection(configValues).Build();
        var resolvedRaw = envRaw ?? (envOnline is null ? null : envOnline.Value ? "true" : "false");
        return new PhaseYTierGuard(config, _ => resolvedRaw);
    }
}

public sealed class PhaseYPendingLedgerTests : IDisposable
{
    private readonly string _outRoot;
    private readonly IPhaseYPendingLedger _ledger;
    private readonly DateTime _fixedClock = new(2026, 5, 6, 12, 0, 0, DateTimeKind.Utc);

    public PhaseYPendingLedgerTests()
    {
        _outRoot = Path.Combine(Path.GetTempPath(), "kan25_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_outRoot);
        var opts = Options.Create(new FirstMovieOptions { OutputRoot = _outRoot });
        _ledger = new PhaseYPendingLedger(opts, NullLogger<PhaseYPendingLedger>.Instance, () => _fixedClock);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_outRoot)) Directory.Delete(_outRoot, recursive: true); }
        catch { /* best-effort */ }
    }

    [Fact]
    public async Task AppendAsync_WritesEntry_AndPersistsToDisk()
    {
        var req = new FirstMovieRenderRequest(RenderTier: RenderTier.PremiumCloud);
        var decision = new PhaseYGuardDecision(false, true, "phase-y-hardware-not-online", "Bring it up.", null);

        var entry = await _ledger.AppendAsync(req, decision, CancellationToken.None);

        entry.RequestHash.Should().NotBeNullOrWhiteSpace();
        entry.RenderTier.Should().Be("PremiumCloud");
        entry.Reason.Should().Be("phase-y-hardware-not-online");
        entry.QueuedAtUtc.Should().Be(_fixedClock.ToString("O"));

        var path = Path.Combine(_outRoot, "pending-render.json");
        File.Exists(path).Should().BeTrue();
        var json = await File.ReadAllTextAsync(path);
        json.Should().Contain("phase-y-hardware-not-online");
    }

    [Fact]
    public async Task AppendAsync_IsIdempotent_OnIdenticalRequestHash()
    {
        var req = new FirstMovieRenderRequest(RenderTier: RenderTier.PremiumCloud, OutputFileName: "out.mp4");
        var decision = new PhaseYGuardDecision(false, true, "phase-y-hardware-not-online", "Bring it up.", null);

        var first = await _ledger.AppendAsync(req, decision, CancellationToken.None);
        var second = await _ledger.AppendAsync(req, decision, CancellationToken.None);

        first.RequestHash.Should().Be(second.RequestHash);
        first.QueuedAtUtc.Should().Be(second.QueuedAtUtc); // identity preserved
        var entries = await _ledger.ListAsync(CancellationToken.None);
        entries.Should().HaveCount(1);
    }

    [Fact]
    public async Task AppendAsync_DistinctRequests_AppendDistinctEntries()
    {
        var decision = new PhaseYGuardDecision(false, true, "phase-y-hardware-not-online", "Bring it up.", null);
        await _ledger.AppendAsync(new FirstMovieRenderRequest(RenderTier: RenderTier.PremiumCloud, OutputFileName: "a.mp4"), decision, CancellationToken.None);
        await _ledger.AppendAsync(new FirstMovieRenderRequest(RenderTier: RenderTier.PremiumCloud, OutputFileName: "b.mp4"), decision, CancellationToken.None);

        var entries = await _ledger.ListAsync(CancellationToken.None);
        entries.Should().HaveCount(2);
        entries.Select(e => e.RequestHash).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task ListAsync_ReturnsEmpty_WhenLedgerMissing()
    {
        var entries = await _ledger.ListAsync(CancellationToken.None);
        entries.Should().BeEmpty();
    }

    [Fact]
    public async Task AppendAsync_SurvivesRestart_ViaSecondLedgerInstance()
    {
        var req = new FirstMovieRenderRequest(RenderTier: RenderTier.PremiumCloud, OutputFileName: "restart.mp4");
        var decision = new PhaseYGuardDecision(false, true, "phase-y-hardware-not-online", "Bring it up.", null);
        await _ledger.AppendAsync(req, decision, CancellationToken.None);

        // Simulate orchestrator restart with a fresh ledger pointing at the
        // same OutputRoot — entry must already be present and the same hash
        // must NOT duplicate on re-submission.
        var opts = Options.Create(new FirstMovieOptions { OutputRoot = _outRoot });
        var second = new PhaseYPendingLedger(opts, NullLogger<PhaseYPendingLedger>.Instance, () => _fixedClock.AddHours(1));

        var existingAfterRestart = await second.ListAsync(CancellationToken.None);
        existingAfterRestart.Should().HaveCount(1);

        await second.AppendAsync(req, decision, CancellationToken.None);
        var afterReSubmit = await second.ListAsync(CancellationToken.None);
        afterReSubmit.Should().HaveCount(1, "re-submission of identical request must not duplicate");
    }

    [Fact]
    public void AppendAsync_Throws_WhenDecisionIsNotQueueable()
    {
        var passDecision = new PhaseYGuardDecision(true, false, null, null, null);
        var act = () => _ledger.AppendAsync(
            new FirstMovieRenderRequest(RenderTier: RenderTier.PremiumCloud),
            passDecision, CancellationToken.None);
        act.Should().ThrowAsync<InvalidOperationException>();
    }
}

public sealed class RenderTierJsonContractTests
{
    [Fact]
    public void RenderTier_RoundTripsAsString()
    {
        var req = new FirstMovieRenderRequest(RenderTier: RenderTier.PremiumCloud);
        var opts = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
        };
        var json = JsonSerializer.Serialize(req, opts);
        json.Should().Contain("\"renderTier\":\"PremiumCloud\"");

        var parsed = JsonSerializer.Deserialize<FirstMovieRenderRequest>(json, opts);
        parsed!.RenderTier.Should().Be(RenderTier.PremiumCloud);
    }

    [Fact]
    public void RenderTier_BackwardCompatible_WhenAbsent()
    {
        var json = "{\"forceRebuild\":false}";
        var opts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var parsed = JsonSerializer.Deserialize<FirstMovieRenderRequest>(json, opts);
        parsed!.RenderTier.Should().BeNull();
    }
}
