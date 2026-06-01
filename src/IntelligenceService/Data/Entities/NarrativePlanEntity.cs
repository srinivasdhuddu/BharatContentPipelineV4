using System;

namespace IntelligenceService.Data.Entities;

/// <summary>BNOS — <c>intel.NarrativePlans</c> root aggregate. One row per locked plan.</summary>
public class NarrativePlanEntity
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string OneLineSentence { get; set; } = string.Empty;
    public int TotalDurationSeconds { get; set; }
    public Guid? JobId { get; set; }
    public string? Language { get; set; }

    /// <summary>SHA-256 of the canonicalised graph + scenes payload — used for content-addressable replay.</summary>
    public string ContentHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
