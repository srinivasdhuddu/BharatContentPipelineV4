using System;
using System.Threading.Tasks;
using Testcontainers.MsSql;
using Testcontainers.RabbitMq;
using Testcontainers.Redis;
using Xunit;

namespace BharatHarness.Fixtures;

/// <summary>
/// HARNESS.1 — Boots the three real infrastructure containers (SQL Server, RabbitMQ,
/// Redis) once per xUnit collection.  Spins through the migration step on the SQL
/// container by invoking <c>SharedLibrary.Data.MigrationExtensions.MigrateAndSeedAsync</c>
/// for each service's DbContext (DATA.8 + DATA.9).
///
/// Per ADR-0007: this fixture is the load-bearing artefact of the test harness; every
/// scenario takes a dependency on it so all 5 baseline scenarios share one infra boot
/// (≤90 s end-to-end on a developer laptop is the budget).
///
/// Boot sequence:
///   1. Start SQL + RabbitMQ + Redis in parallel (Testcontainers).
///   2. Wait for ready — health checks (`SELECT 1`, `rabbitmq-diagnostics ping`, Redis `PING`).
///   3. Run every <c>DbContext.MigrateAsync()</c> (Orchestrator + Lab + Provenance + Audit).
///   4. Run every registered <c>ISeed&lt;TContext&gt;</c> seed pack (DATA.9).
///   5. Declare RabbitMQ topology via <c>TopologyDeclarer</c> (RELI.2).
///   6. Yield <see cref="IServiceProvider"/> per microservice via <see cref="ServiceHostBuilder"/>.
///
/// Tear-down: containers disposed in reverse order; mounted volumes cleaned.
/// </summary>
public sealed class HarnessFixture : IAsyncLifetime
{
    private MsSqlContainer? _sql;
    private RabbitMqContainer? _rabbit;
    private RedisContainer? _redis;

    /// <summary>Boot timestamp pinned for determinism.</summary>
    public static readonly DateTime FrozenUtc = new(2026, 01, 01, 0, 0, 0, DateTimeKind.Utc);

    public string SqlConnectionString => _sql?.GetConnectionString()
        ?? throw new InvalidOperationException("SQL container not started.");
    public string RabbitMqConnectionString => _rabbit?.GetConnectionString()
        ?? throw new InvalidOperationException("RabbitMQ container not started.");
    public string RedisConnectionString => _redis?.GetConnectionString()
        ?? throw new InvalidOperationException("Redis container not started.");

    public async Task InitializeAsync()
    {
        _sql = new MsSqlBuilder()
            .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
            .WithPassword("Bharat!Harness#2026")
            .Build();
        _rabbit = new RabbitMqBuilder()
            .WithImage("rabbitmq:3.13-management-alpine")
            .WithUsername("bharat-harness")
            .WithPassword("bharat-harness")
            .Build();
        _redis = new RedisBuilder()
            .WithImage("redis:7-alpine")
            .Build();

        await Task.WhenAll(
            _sql.StartAsync(),
            _rabbit.StartAsync(),
            _redis.StartAsync());

        // TODO at full HARNESS.7 wire-up:
        //  • run MigrateAndSeedAsync<PipelineDbContext> + LabDbContext + ProvenanceDbContext + AuditDbContext
        //  • call TopologyDeclarer to declare 6 exchanges + 6 DLQs (RELI.2)
        //  • spin one WebApplicationFactory per microservice via ServiceHostBuilder
    }

    public async Task DisposeAsync()
    {
        if (_redis is not null)  await _redis.DisposeAsync();
        if (_rabbit is not null) await _rabbit.DisposeAsync();
        if (_sql is not null)    await _sql.DisposeAsync();
    }
}

/// <summary>Shared collection so all scenarios reuse the same infra boot.</summary>
[CollectionDefinition(nameof(HarnessCollection))]
public sealed class HarnessCollection : ICollectionFixture<HarnessFixture> { }
