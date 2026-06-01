// Bharat Cinema OS - ProceduralAssetEngine SqlServerAssetCache LIVE tests.
//
// Env-gated `RUN_PAE_CACHE_LIVE=1` round-trip against the existing
// SQL Server instance defined in docker-compose.yml (`bharat_sqlserver`).
//
// Connection string is read from `PAE_CACHE_LIVE_CONN`, falling back
// to the standard `ConnectionStrings__SqlServer` env var. Defaults
// target the docker-compose-mapped port 14333 with the local SA
// password env (mirrors infra/runbooks).
//
// The FILE + CLASS name carry "Live" so this whole suite is auto-
// excluded from the charter test filter
//   --filter "FullyQualifiedName!~Live&FullyQualifiedName!~E2E&FullyQualifiedName!~LiveService"
// and never blocks the deterministic CI run.

using System;
using System.Numerics;
using System.Threading.Tasks;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using Xunit;

namespace IntegrationTests.Pae;

[Trait("Phase", "Pae-AssetCache-LiveSqlServer")]
public sealed class LiveSqlServerAssetCacheTests : IAsyncLifetime
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-04T12:00:00Z";

    private static bool LiveMode =>
        string.Equals(Environment.GetEnvironmentVariable("RUN_PAE_CACHE_LIVE"), "1", StringComparison.Ordinal);

    private static string? ConnectionString =>
        Environment.GetEnvironmentVariable("PAE_CACHE_LIVE_CONN")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__SqlServer");

    public async Task InitializeAsync()
    {
        if (!LiveMode) return;
        var cs = ConnectionString ?? throw new InvalidOperationException(
            "RUN_PAE_CACHE_LIVE=1 set but neither PAE_CACHE_LIVE_CONN nor ConnectionStrings__SqlServer is configured.");
        await PaeSchemaMigration.DropAsync(cs);  // start clean
        await PaeSchemaMigration.ApplyAsync(cs);
    }

    public async Task DisposeAsync()
    {
        if (!LiveMode) return;
        var cs = ConnectionString!;
        await PaeSchemaMigration.DropAsync(cs);
    }

    private static AssetRequest BuildSigned(long seed = 42, string role = "krishna")
    {
        var draft = AssetRequestSigner.Assemble(
            "job_live_pae", ArchetypeKind.Humanoid, role, "n01telugu",
            "0000000000000000000000000000000000000000000000000000000000000001",
            seed, FixedUtcIso);
        return AssetRequestSigner.Sign(draft, D, E, N);
    }

    [Fact]
    public void Live_RoundTrip_Put_Then_TryGet()
    {
        if (!LiveMode) return;
        var cache = new SqlServerAssetCache(ConnectionString!, E, N);

        var req = BuildSigned(seed: 11);
        var emit = ProceduralAssetEngine.Emit(req, D, E, N);

        cache.Put(req, emit);

        var hit = cache.TryGet(req.RequestHashBlake2b);
        hit.Should().NotBeNull();
        hit!.PythonScript.Should().Be(emit.PythonScript);
        hit.Manifest.ManifestHashBlake2b.Should().Be(emit.Manifest.ManifestHashBlake2b);
        hit.Manifest.SignatureHex.Should().Be(emit.Manifest.SignatureHex);
        hit.Manifest.VisemeChannelCount.Should().Be(emit.Manifest.VisemeChannelCount);
        hit.Manifest.EmotionChannelCount.Should().Be(emit.Manifest.EmotionChannelCount);
    }

    [Fact]
    public void Live_Miss_Returns_Null()
    {
        if (!LiveMode) return;
        var cache = new SqlServerAssetCache(ConnectionString!, E, N);
        cache.TryGet("0000000000000000000000000000000000000000000000000000000000000000")
             .Should().BeNull();
    }

    [Fact]
    public void Live_Idempotent_RePut_Identical_Payload()
    {
        if (!LiveMode) return;
        var cache = new SqlServerAssetCache(ConnectionString!, E, N);
        var req = BuildSigned(seed: 22);
        var emit = ProceduralAssetEngine.Emit(req, D, E, N);

        cache.Put(req, emit);
        cache.Put(req, emit); // identical — no throw

        cache.TryGet(req.RequestHashBlake2b).Should().NotBeNull();
    }

    [Fact]
    public void Live_Put_Refuses_Manifest_Request_Hash_Mismatch()
    {
        if (!LiveMode) return;
        var cache = new SqlServerAssetCache(ConnectionString!, E, N);
        var req = BuildSigned(seed: 33);
        var emit = ProceduralAssetEngine.Emit(req, D, E, N);
        var forged = emit with
        {
            Manifest = emit.Manifest with { RequestHashBlake2b = new string('0', 64) },
        };

        Action a = () => cache.Put(req, forged);
        a.Should().Throw<InvalidOperationException>()
         .WithMessage("rcos.pae.cache|manifest-request-hash-mismatch");
    }

    [Fact]
    public void Live_Wrong_Public_Key_Evicts_On_TryGet()
    {
        if (!LiveMode) return;
        // Writer with correct key.
        var writer = new SqlServerAssetCache(ConnectionString!, E, N);
        var req = BuildSigned(seed: 44);
        var emit = ProceduralAssetEngine.Emit(req, D, E, N);
        writer.Put(req, emit);

        // Reader with WRONG public key — verify-on-read must auto-evict.
        var wrongReader = new SqlServerAssetCache(ConnectionString!, eExp: 23, n: 4087);
        wrongReader.TryGet(req.RequestHashBlake2b).Should().BeNull();

        // And the writer must now also miss (row was evicted).
        writer.TryGet(req.RequestHashBlake2b).Should().BeNull();
    }

    [Fact]
    public void Live_Migration_Apply_Is_Idempotent()
    {
        if (!LiveMode) return;
        // ApplyAsync was already called in InitializeAsync — calling again
        // must not throw.
        PaeSchemaMigration.ApplyAsync(ConnectionString!).GetAwaiter().GetResult();
    }
}
