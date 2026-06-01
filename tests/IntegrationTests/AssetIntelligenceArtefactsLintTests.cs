// AI.0 — Asset Intelligence artefacts lint.
//
// Asserts the SharedLibrary cold-start impls + AssetIntelligenceService project
// shell are present, contracts are locked, BGM-skip discipline is enforced, and
// MessageCatalog has the AI.7 entries.

using System.IO;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Contracts._Catalog;
using SharedLibrary.Contracts.Asset.V1;
using SharedLibrary.Intelligence.Assets;
using Xunit;

namespace IntegrationTests;

public class AssetIntelligenceArtefactsLintTests
{
    private static readonly string Repo =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    public static TheoryData<string> RequiredFiles => new()
    {
        "src/SharedLibrary/Contracts/Asset/V1/AssetIntelligenceContracts.cs",
        "src/SharedLibrary/Intelligence/Assets/IAssetIntelligence.cs",
        "src/SharedLibrary/Intelligence/Assets/HeuristicAssetPlanner.cs",
        "src/SharedLibrary/Intelligence/Assets/ExactKeyAvailabilityProbe.cs",
        "src/SharedLibrary/Intelligence/Assets/HeuristicEtaCalculator.cs",
        "src/SharedLibrary/Intelligence/Assets/InMemoryAssetWorkerPool.cs",
        "src/SharedLibrary/Intelligence/Assets/FsGlobalLibrarian.cs",
        "src/SharedLibrary/Intelligence/Assets/InProcessReadinessGate.cs",
        "src/SharedLibrary/Intelligence/Assets/FsJobWorkspaceBuilder.cs",
        "src/AssetIntelligenceService/AssetIntelligenceService.csproj",
        "src/AssetIntelligenceService/Program.cs",
        "src/AssetIntelligenceService/Dockerfile",
        "src/AssetIntelligenceService/Data/AiDbContext.cs",
        "src/AssetIntelligenceService/Services/EfAssetRegistryStore.cs",
        "src/AssetIntelligenceService/Controllers/AssetManifestsController.cs",
    };

    [Theory]
    [MemberData(nameof(RequiredFiles))]
    public void RequiredFile_Exists(string relative)
    {
        var p = Path.Combine(Repo, relative.Replace('/', Path.DirectorySeparatorChar));
        File.Exists(p).Should().BeTrue($"AI.0 requires {relative}");
    }

    [Fact]
    public void AssetKind_HasSixLockedValues()
    {
        var values = Enum.GetNames(typeof(AssetKind));
        values.Should().BeEquivalentTo(new[]
        {
            "Character", "Background", "Prop", "Voice", "Bgm", "Other",
        }, "AssetKind taxonomy is locked at AI.0 — adding values requires a contract migration.");
    }

    [Fact]
    public async Task GlobalLibrarian_BgmKind_RegisterReturnsNull()
    {
        var lib = new FsGlobalLibrarian(new InMemoryAssetRegistryStore(), Path.GetTempPath());
        var result = await lib.RegisterAsync(
            AssetKind.Bgm, "any", "telugu", "abc123",
            sourceAbsolutePath: "C:/does-not-matter.mp3",
            CancellationToken.None);
        result.Should().BeNull("BGM lives in the licensed pool — never promoted from a job (tracker §3.2 #4).");
    }

    [Fact]
    public async Task EtaCalculator_AppliesNativityWeight()
    {
        var calc = new HeuristicEtaCalculator();
        var manifest = new AssetManifestV1(
            Guid.NewGuid(), Guid.NewGuid(),
            "te", new[] { "te" },
            new[] { new AssetItem(AssetKind.Character, "krishna", "telugu", "h", new[] { 1 }) },
            DateTime.UtcNow, "test");
        var miss = new AssetResolution(
            Guid.NewGuid(), manifest.JobId, manifest.Id, "Character:krishna:telugu:h",
            AssetResolutionVerdict.Miss, null, Guid.NewGuid(), DateTime.UtcNow);
        var eta = await calc.EstimateAsync(manifest, new[] { miss }, currentQueueDepth: 0, CancellationToken.None);
        eta.NativityWeighted.Should().BeTrue("telugu nativity must trigger the India weight.");
        eta.P90Seconds.Should().BeGreaterThan(eta.P50Seconds);
    }

    [Fact]
    public async Task ReadinessGate_FiresOnceOnly()
    {
        var gate = new InProcessReadinessGate();
        var item = new AssetItem(AssetKind.Character, "x", "telugu", "h", new[] { 1 });
        var manifest = new AssetManifestV1(
            Guid.NewGuid(), Guid.NewGuid(), "te", new[] { "te" },
            new[] { item }, DateTime.UtcNow, "test");
        await gate.RegisterManifestAsync(manifest, CancellationToken.None);

        var hit = new AssetResolution(
            Guid.NewGuid(), manifest.JobId, manifest.Id, item.Key,
            AssetResolutionVerdict.ExactKeyHit, Guid.NewGuid(), null, DateTime.UtcNow);

        var first  = await gate.RecordResolutionAsync(hit, CancellationToken.None);
        var second = await gate.RecordResolutionAsync(hit, CancellationToken.None);

        first.Should().NotBeNull("100 % terminal => fire AssetReadyEvent.");
        second.Should().BeNull("ReadinessGate must fire exactly once per manifest.");
        first!.TotalItems.Should().Be(1);
        first.ReusedItems.Should().Be(1);
        first.GeneratedItems.Should().Be(0);
    }

    [Fact]
    public void MessageCatalog_HasAssetReadyEntry()
    {
        var entries = MessageCatalog.Entries.Where(e =>
            e.Payload == typeof(AssetReadyEvent)).ToList();
        entries.Should().ContainSingle();
        entries[0].Producer.Should().Be("AssetIntelligenceService");
        entries[0].RoutingKey.Should().Be("asset.manifest.ready");
        entries[0].Consumers.Should().Contain("OrchestratorService").And.Contain("CinematicRenderService");
    }

    [Fact]
    public void MessageCatalog_HasAssetGeneratedEntry()
    {
        var entries = MessageCatalog.Entries.Where(e =>
            e.Payload == typeof(AssetGeneratedEvent)).ToList();
        entries.Should().ContainSingle();
        entries[0].Producer.Should().Be("AssetIntelligenceService");
        entries[0].RoutingKey.Should().Be("asset.item.generated");
    }

    [Fact]
    public void Slnx_Includes_AssetIntelligenceService()
    {
        var slnx = File.ReadAllText(Path.Combine(Repo, "BharatContentPipelineV3.slnx"));
        slnx.Should().Contain("AssetIntelligenceService.csproj");
    }

    [Fact]
    public void Compose_Includes_AssetIntelligenceService()
    {
        var compose = File.ReadAllText(Path.Combine(Repo, "docker-compose.yml"));
        compose.Should().Contain("assetintelligenceservice:");
        compose.Should().Contain("\"5016:8080\"");
    }

    [Fact]
    public void Ocelot_Has_IntelligenceRoute()
    {
        var ocelot = File.ReadAllText(Path.Combine(Repo, "src/ApiGateway/ocelot.json"));
        ocelot.Should().Contain("/api/intelligence/{everything}");
        ocelot.Should().Contain("\"assetintelligenceservice\"");
    }
}
