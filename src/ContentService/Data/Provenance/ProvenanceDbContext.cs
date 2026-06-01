using System;
using Microsoft.EntityFrameworkCore;

namespace ContentService.Data.Provenance;

/// <summary>
/// DATA.6 — Provenance ledger.  Locked by ADR-0009.
/// Every editorial action that contributes to the final video lands here BEFORE
/// the YouTube upload contract can be signed.  Append-only.
/// </summary>
public sealed class ProvenanceDbContext : DbContext
{
    public ProvenanceDbContext(DbContextOptions<ProvenanceDbContext> options) : base(options) { }

    public DbSet<ProvenanceLedger> Ledgers => Set<ProvenanceLedger>();
    public DbSet<ProvenanceEntry>  Entries => Set<ProvenanceEntry>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.HasDefaultSchema("provenance");

        b.Entity<ProvenanceLedger>(e =>
        {
            e.HasKey(x => x.JobId);
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
        });

        b.Entity<ProvenanceEntry>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.JobId);
            e.HasIndex(x => new { x.JobId, x.EntryKind });
            e.Property(x => x.EntryKind).HasMaxLength(64).IsRequired();
            e.Property(x => x.ActorIdentityId).HasMaxLength(256).IsRequired();
            e.Property(x => x.PayloadJson).HasColumnType("nvarchar(max)");
            // Append-only: no Update path is exposed in repos.  Corrections add new rows.
        });
    }
}

/// <summary>One ledger per job.  Tracks completeness for the upload-gate check.</summary>
public sealed class ProvenanceLedger
{
    public Guid JobId { get; set; }
    public string Status { get; set; } = "Open"; // Open | Sealed
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? SealedAtUtc { get; set; }
    public bool TopicJustificationCaptured { get; set; }
    public bool ScriptDecisionsCaptured     { get; set; }
    public bool ReviewDecisionsCaptured     { get; set; }
    public bool BgmDecisionCaptured         { get; set; }
    public bool CulturalReviewCaptured      { get; set; }
}

/// <summary>One immutable row per editorial action.</summary>
public sealed class ProvenanceEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    public string EntryKind { get; set; } = string.Empty;
    // Examples: TopicSelected, ScriptEdited, ReviewApproved, ReviewRejected,
    // BgmSelected, CulturalReviewed, AssetOverride, UploadConfirmed.
    public string ActorIdentityId { get; set; } = string.Empty;  // AAD oid OR "system:<service>"
    public string PayloadJson { get; set; } = "{}";
    public Guid? CausationId { get; set; }   // Points to the entry being corrected, if any.
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}
