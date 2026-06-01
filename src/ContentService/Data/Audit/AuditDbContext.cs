using System;
using Microsoft.EntityFrameworkCore;

namespace ContentService.Data.Audit;

/// <summary>
/// DATA.7 — Audit ledger.  Locked by §3.3 #5 (M8 audit).  Captures the
/// ML-driven validators' verdicts (cultural sensitivity, brand fit, retention
/// scores, etc.) — orthogonal to the editorial-action ledger in
/// <c>provenance.*</c>.
/// </summary>
public sealed class AuditDbContext : DbContext
{
    public AuditDbContext(DbContextOptions<AuditDbContext> options) : base(options) { }

    public DbSet<AuditReport>      Reports      => Set<AuditReport>();
    public DbSet<AuditCheckResult> CheckResults => Set<AuditCheckResult>();
    public DbSet<AuditHistoryRow>  History      => Set<AuditHistoryRow>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.HasDefaultSchema("audit");

        b.Entity<AuditReport>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.JobId);
            e.Property(x => x.Verdict).HasMaxLength(16).IsRequired();
        });

        b.Entity<AuditCheckResult>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ReportId, x.CheckName });
            e.Property(x => x.CheckName).HasMaxLength(64).IsRequired();
            e.Property(x => x.Outcome).HasMaxLength(16).IsRequired();
            e.Property(x => x.DetailsJson).HasColumnType("nvarchar(max)");
        });

        b.Entity<AuditHistoryRow>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.JobId, x.OccurredAtUtc });
            e.Property(x => x.Event).HasMaxLength(64).IsRequired();
            e.Property(x => x.PayloadJson).HasColumnType("nvarchar(max)");
        });
    }
}

public sealed class AuditReport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    public string Verdict { get; set; } = "Pending"; // Pending | Pass | Warn | Fail
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? FinalisedAtUtc { get; set; }
}

public sealed class AuditCheckResult
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReportId { get; set; }
    public string CheckName { get; set; } = string.Empty;
    public string Outcome { get; set; } = "Pass";   // Pass | Warn | Fail | Skipped
    public double? Score { get; set; }
    public string DetailsJson { get; set; } = "{}";
    public DateTime EvaluatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class AuditHistoryRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    public string Event { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = "{}";
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}
