using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IntelligenceService.Data;

/// <summary>
/// BNOS — startup hosted service that runs the raw-SQL migration script(s)
/// shipped under <c>Data/Migrations/BNOS{NN}_*.sql</c> against the SQL Server
/// database in dependency order. Idempotent (every <c>CREATE</c> is guarded).
/// </summary>
/// <remarks>
/// Mirrors LabService's startup convention. When EF Core migration tooling is
/// adopted (Commit 7 may switch), this becomes a thin shim that calls
/// <c>db.Database.Migrate()</c> instead.
/// </remarks>
public sealed class IntelMigrationRunner : IHostedService
{
    private readonly IServiceProvider _sp;
    private readonly ILogger<IntelMigrationRunner> _log;
    private readonly IHostEnvironment _env;

    public IntelMigrationRunner(
        IServiceProvider sp,
        ILogger<IntelMigrationRunner> log,
        IHostEnvironment env)
    {
        _sp = sp;
        _log = log;
        _env = env;
    }

    public async Task StartAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IntelDbContext>();

            var migrationsDir = Path.Combine(AppContext.BaseDirectory, "Data", "Migrations");
            if (!Directory.Exists(migrationsDir))
            {
                _log.LogWarning("IntelMigrationRunner: migrations directory '{Dir}' not found; skipping.", migrationsDir);
                return;
            }

            var files = Directory.GetFiles(migrationsDir, "BNOS*_*.sql");
            Array.Sort(files, StringComparer.Ordinal);

            foreach (var file in files)
            {
                var sql = await File.ReadAllTextAsync(file, ct);
                _log.LogInformation("IntelMigrationRunner: applying {File} ({Bytes} bytes)", Path.GetFileName(file), sql.Length);
                await db.Database.ExecuteSqlRawAsync(sql, ct);
            }

            _log.LogInformation("IntelMigrationRunner: {Count} migration script(s) applied.", files.Length);
        }
        catch (Exception ex)
        {
            // Never fail startup — log and continue. The DbContext will surface
            // any operational issues at first request.
            _log.LogError(ex, "IntelMigrationRunner: migration apply failed. Service will continue starting.");
        }
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
