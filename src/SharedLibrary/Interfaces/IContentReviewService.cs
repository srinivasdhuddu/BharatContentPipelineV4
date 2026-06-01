using SharedLibrary.Enums;
using SharedLibrary.Models.Database;

namespace SharedLibrary.Interfaces;

/// <summary>
/// Content review service interface - validates content before upload.
/// Performs policy compliance, content safety, and SEO validation.
/// </summary>
public interface IContentReviewService
{
    /// <summary>Run all review checks on the content.</summary>
    Task<ContentReviewResult> ReviewContentAsync(ContentReviewRequest request, CancellationToken ct = default);
    
    /// <summary>Check if content passes all critical checks (no errors).</summary>
    Task<bool> PassesCriticalChecksAsync(Guid languageJobId, CancellationToken ct = default);
}

/// <summary>
/// Request for content review.
/// </summary>
public class ContentReviewRequest
{
    public Guid JobId { get; set; }
    public Guid LanguageJobId { get; set; }
    public Language Language { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string NarrationText { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = [];
    public string? ThumbnailText { get; set; }
    public string? VideoUrl { get; set; }
    public string? AudioUrl { get; set; }
}

/// <summary>
/// Result of content review.
/// </summary>
public class ContentReviewResult
{
    public ReviewResult OverallResult { get; set; }
    public List<ReviewCheckResult> Checks { get; set; } = [];
    public bool CanProceedToUpload => OverallResult != ReviewResult.Error;
    public int TotalChecks => Checks.Count;
    public int PassedChecks => Checks.Count(c => c.Result == ReviewResult.Passed);
    public int WarningChecks => Checks.Count(c => c.Result == ReviewResult.Warning);
    public int ErrorChecks => Checks.Count(c => c.Result == ReviewResult.Error);
    
    public static ContentReviewResult Passed() => new()
    {
        OverallResult = ReviewResult.Passed
    };
    
    public static ContentReviewResult WithWarnings(List<ReviewCheckResult> checks) => new()
    {
        OverallResult = ReviewResult.Warning,
        Checks = checks
    };
    
    public static ContentReviewResult WithErrors(List<ReviewCheckResult> checks) => new()
    {
        OverallResult = ReviewResult.Error,
        Checks = checks
    };
}

/// <summary>
/// Individual review check result.
/// </summary>
public class ReviewCheckResult
{
    public string CheckName { get; set; } = string.Empty;
    public string CheckCategory { get; set; } = string.Empty; // Policy, Safety, SEO
    public string Field { get; set; } = string.Empty;
    public ReviewResult Result { get; set; }
    public string? Message { get; set; }
    public string? SuggestedFix { get; set; }
    public double? ConfidenceScore { get; set; }
    
    public static ReviewCheckResult Pass(string name, string category, string field) => new()
    {
        CheckName = name,
        CheckCategory = category,
        Field = field,
        Result = ReviewResult.Passed
    };
    
    public static ReviewCheckResult Warn(string name, string category, string field, string message, string? suggestedFix = null) => new()
    {
        CheckName = name,
        CheckCategory = category,
        Field = field,
        Result = ReviewResult.Warning,
        Message = message,
        SuggestedFix = suggestedFix
    };
    
    public static ReviewCheckResult Error(string name, string category, string field, string message, string? suggestedFix = null) => new()
    {
        CheckName = name,
        CheckCategory = category,
        Field = field,
        Result = ReviewResult.Error,
        Message = message,
        SuggestedFix = suggestedFix
    };
}
