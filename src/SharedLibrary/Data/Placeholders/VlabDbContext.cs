using System;
using Microsoft.EntityFrameworkCore;

namespace SharedLibrary.Data.Placeholders;

// =============================================================================
//  DATA.5 placeholder — VlabDbContext
//
//  ⚠️  Provisional location.  Relocates to
//      src/VideoLabService/Data/VlabDbContext.cs at VL.0.
//
//  Schema:  vlab
//  Tables:  vlab.TimelineSnapshots   — every "Save" in Video Lab
//           vlab.UserVoiceClips      — uploaded re-record clips
//           vlab.SegmentCache        — content-hash → rendered segment path
// =============================================================================

public sealed class VlabDbContext : DbContext
{
    public VlabDbContext(DbContextOptions<VlabDbContext> options) : base(options) { }

    public DbSet<TimelineSnapshotEntity> TimelineSnapshots => Set<TimelineSnapshotEntity>();
    public DbSet<UserVoiceClipEntity>    UserVoiceClips    => Set<UserVoiceClipEntity>();
    public DbSet<SegmentCacheEntity>     SegmentCache      => Set<SegmentCacheEntity>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.HasDefaultSchema("vlab");

        b.Entity<TimelineSnapshotEntity>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.JobId, x.CreatedAtUtc });
            e.HasIndex(x => x.ParentId);
            e.Property(x => x.RenderIrJson).HasColumnType("nvarchar(max)");
        });

        b.Entity<UserVoiceClipEntity>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.JobId, x.SceneNumber });
            e.Property(x => x.RelativePath).HasMaxLength(512).IsRequired();
        });

        b.Entity<SegmentCacheEntity>(e =>
        {
            e.HasKey(x => x.ContentHash);
            e.Property(x => x.ContentHash).HasMaxLength(128);
            e.Property(x => x.SegmentPath).HasMaxLength(512).IsRequired();
        });
    }
}

public sealed class TimelineSnapshotEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    public Guid? ParentId { get; set; }
    public string RenderIrJson { get; set; } = "{}";
    public string? Note { get; set; }
    public string? AuthorIdentityId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsAutoSave { get; set; }
    public bool IsPublished { get; set; }
}

public sealed class UserVoiceClipEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    public int SceneNumber { get; set; }
    public string RelativePath { get; set; } = string.Empty;
    public double DurationSeconds { get; set; }
    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;
    public string? UploadedBy { get; set; }
}

public sealed class SegmentCacheEntity
{
    public string ContentHash { get; set; } = string.Empty;
    public string SegmentPath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastAccessedUtc { get; set; } = DateTime.UtcNow;
}
