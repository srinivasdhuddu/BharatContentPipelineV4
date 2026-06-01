using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace SharedLibrary.Data;

/// <summary>
/// DATA.8 — Auto-migrate-on-startup helper.  Locked by ADR-0010.
///
/// Usage in a service's <c>Program.cs</c>:
/// <code>
///   var app = builder.Build();
///   await app.Services.MigrateAndSeedAsync&lt;PipelineDbContext&gt;();
/// </code>
///
/// Honours <c>MIGRATE_ON_STARTUP=false</c> (env var) — production deployments
/// that prefer explicit out-of-band migration set this and run
/// <c>dotnet ef database update</c> as a separate pipeline step.
///
/// Idempotent: <see cref="DatabaseFacade.MigrateAsync"/> is a no-op when the
/// schema is already at the latest migration.
/// </summary>
public static class MigrationExtensions
{
    public const string EnvOptOut = "MIGRATE_ON_STARTUP";

    /// <summary>
    /// Apply pending migrations + run any <see cref="ISeed{TContext}"/> registered
    /// in the service collection for <typeparamref name="TContext"/>.
    /// </summary>
    public static async Task MigrateAndSeedAsync<TContext>(
        this IServiceProvider services,
        CancellationToken ct = default)
        where TContext : DbContext
    {
        var optOut = Environment.GetEnvironmentVariable(EnvOptOut);
        if (string.Equals(optOut, "false", StringComparison.OrdinalIgnoreCase))
        {
            // Explicit opt-out — caller will run migrations out-of-band.
            return;
        }

        await using var scope = services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("Migration");
        var ctx = sp.GetRequiredService<TContext>();

        logger.LogInformation("Applying migrations for {Context}", typeof(TContext).Name);
        await ctx.Database.MigrateAsync(ct);
        logger.LogInformation("Migrations done for {Context}", typeof(TContext).Name);

        var seeds = sp.GetServices<ISeed<TContext>>();
        foreach (var seed in seeds)
        {
            logger.LogInformation("Seed {Seed} starting", seed.GetType().Name);
            await seed.SeedAsync(ctx, ct);
            await ctx.SaveChangesAsync(ct);
            logger.LogInformation("Seed {Seed} done", seed.GetType().Name);
        }
    }
}

/// <summary>
/// Marker for an idempotent seed that targets a specific <see cref="DbContext"/>.
/// Implementations MUST be safe to run on every startup (use MERGE / IF NOT EXISTS
/// / "add if missing" semantics — never blind INSERT).
/// </summary>
public interface ISeed<TContext> where TContext : DbContext
{
    Task SeedAsync(TContext context, CancellationToken ct);
}
