using SharedLibrary.Enums;

namespace SharedLibrary.Models.Database;

/// <summary>
/// Review result entity - stores AI review results for content.
/// </summary>
public class ReviewResultEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LanguageJobId { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // REVIEW RESULTS
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Overall review result</summary>
    public ReviewResult OverallResult { get; set; } = ReviewResult.Pending;
    
    /// <summary>Total checks performed</summary>
    public int TotalChecks { get; set; }
    
    /// <summary>Checks that passed</summary>
    public int PassedChecks { get; set; }
    
    /// <summary>Checks with warnings</summary>
    public int WarningChecks { get; set; }
    
    /// <summary>Checks with errors</summary>
    public int ErrorChecks { get; set; }
    
    /// <summary>Unresolved issues count</summary>
    public int UnresolvedIssues { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // INDIVIDUAL CHECKS (JSON arrays for flexibility)
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Title review result (JSON)</summary>
    public string? TitleReviewJson { get; set; }
    
    /// <summary>Description review result (JSON)</summary>
    public string? DescriptionReviewJson { get; set; }
    
    /// <summary>Narration review result (JSON)</summary>
    public string? NarrationReviewJson { get; set; }
    
    /// <summary>Tags review result (JSON)</summary>
    public string? TagsReviewJson { get; set; }
    
    /// <summary>All review items (JSON array)</summary>
    public string? ReviewItemsJson { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // POLICY CHECKS
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>YouTube policy compliance check passed</summary>
    public bool YouTubePolicyPassed { get; set; }
    
    /// <summary>Content safety check passed</summary>
    public bool ContentSafetyPassed { get; set; }
    
    /// <summary>Copyright check passed</summary>
    public bool CopyrightCheckPassed { get; set; }
    
    /// <summary>Policy violation details (JSON)</summary>
    public string? PolicyViolationsJson { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // APPROVAL STATUS
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Whether content is approved for upload</summary>
    public bool IsApprovedForUpload { get; set; }
    
    /// <summary>User who approved</summary>
    public string? ApprovedBy { get; set; }
    
    /// <summary>Approval timestamp</summary>
    public DateTime? ApprovedAt { get; set; }
    
    /// <summary>Rejection reason (if rejected)</summary>
    public string? RejectionReason { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // TIMESTAMPS
    // ══════════════════════════════════════════════════════════════════════════
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    
    // ══════════════════════════════════════════════════════════════════════════
    // NAVIGATION
    // ══════════════════════════════════════════════════════════════════════════
    
    public LanguageJobEntity? LanguageJob { get; set; }
}
