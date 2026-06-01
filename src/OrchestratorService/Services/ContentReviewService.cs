using SharedLibrary.Enums;
using SharedLibrary.Interfaces;

namespace OrchestratorService.Services;

/// <summary>
/// Content review service implementation - validates content before upload.
/// MANDATORY before upload - errors BLOCK, warnings allow with notice.
/// </summary>
public class ContentReviewService : IContentReviewService
{
    private readonly ILogger<ContentReviewService> _logger;

    public ContentReviewService(ILogger<ContentReviewService> logger)
    {
        _logger = logger;
    }

    public async Task<ContentReviewResult> ReviewContentAsync(ContentReviewRequest request, CancellationToken ct = default)
    {
        _logger.LogInformation("Running content review. LanguageJobId={LanguageJobId}, Language={Language}",
            request.LanguageJobId, request.Language);

        var checks = new List<ReviewCheckResult>();

        // ═══════════════════════════════════════════════════════════════════════════
        // POLICY COMPLIANCE CHECKS
        // ═══════════════════════════════════════════════════════════════════════════
        
        // Title length check
        if (request.Title.Length < 10)
        {
            checks.Add(ReviewCheckResult.Warn("TitleLength", "Policy", "Title",
                "Title is too short. Recommended minimum: 10 characters",
                "Add more descriptive words to the title"));
        }
        else if (request.Title.Length > 100)
        {
            checks.Add(ReviewCheckResult.Warn("TitleLength", "Policy", "Title",
                "Title is too long. YouTube may truncate it",
                "Shorten to under 100 characters"));
        }
        else
        {
            checks.Add(ReviewCheckResult.Pass("TitleLength", "Policy", "Title"));
        }

        // Description length check
        if (request.Description.Length < 50)
        {
            checks.Add(ReviewCheckResult.Warn("DescriptionLength", "Policy", "Description",
                "Description is too short. Recommended minimum: 50 characters",
                "Add more context about the video content"));
        }
        else
        {
            checks.Add(ReviewCheckResult.Pass("DescriptionLength", "Policy", "Description"));
        }

        // Tags check
        if (request.Tags.Count < 3)
        {
            checks.Add(ReviewCheckResult.Warn("TagCount", "Policy", "Tags",
                "Fewer than 3 tags. More tags improve discoverability",
                "Add more relevant tags"));
        }
        else
        {
            checks.Add(ReviewCheckResult.Pass("TagCount", "Policy", "Tags"));
        }

        // ═══════════════════════════════════════════════════════════════════════════
        // CONTENT SAFETY CHECKS
        // ═══════════════════════════════════════════════════════════════════════════
        
        // Check for potentially harmful content
        var safetyCheck = await CheckContentSafetyAsync(request.Title, request.Description, request.NarrationText, ct);
        checks.Add(safetyCheck);

        // Check for spam patterns
        var spamCheck = CheckForSpamPatterns(request.Title, request.Tags);
        checks.Add(spamCheck);

        // ═══════════════════════════════════════════════════════════════════════════
        // SEO CHECKS
        // ═══════════════════════════════════════════════════════════════════════════
        
        // Keyword density check
        var keywordCheck = CheckKeywordOptimization(request.Title, request.Description, request.Tags);
        checks.Add(keywordCheck);

        // Thumbnail text check
        if (string.IsNullOrEmpty(request.ThumbnailText))
        {
            checks.Add(ReviewCheckResult.Warn("ThumbnailText", "SEO", "ThumbnailText",
                "No thumbnail text provided. Text on thumbnails can improve CTR",
                "Add eye-catching text for the thumbnail"));
        }
        else if (request.ThumbnailText.Length > 50)
        {
            checks.Add(ReviewCheckResult.Warn("ThumbnailText", "SEO", "ThumbnailText",
                "Thumbnail text is too long. Keep it short and punchy",
                "Shorten to under 50 characters"));
        }
        else
        {
            checks.Add(ReviewCheckResult.Pass("ThumbnailText", "SEO", "ThumbnailText"));
        }

        // Determine overall result
        var hasErrors = checks.Any(c => c.Result == ReviewResult.Error);
        var hasWarnings = checks.Any(c => c.Result == ReviewResult.Warning);

        ReviewResult overallResult;
        if (hasErrors)
        {
            overallResult = ReviewResult.Error;
        }
        else if (hasWarnings)
        {
            overallResult = ReviewResult.Warning;
        }
        else
        {
            overallResult = ReviewResult.Passed;
        }

        _logger.LogInformation(
            "Content review completed. LanguageJobId={LanguageJobId}, Result={Result}, " +
            "Passed={Passed}, Warnings={Warnings}, Errors={Errors}",
            request.LanguageJobId, overallResult,
            checks.Count(c => c.Result == ReviewResult.Passed),
            checks.Count(c => c.Result == ReviewResult.Warning),
            checks.Count(c => c.Result == ReviewResult.Error));

        return new ContentReviewResult
        {
            OverallResult = overallResult,
            Checks = checks
        };
    }

    public async Task<bool> PassesCriticalChecksAsync(Guid languageJobId, CancellationToken ct = default)
    {
        // This would check the stored review result
        // For now, return true as placeholder
        await Task.CompletedTask;
        return true;
    }

    private async Task<ReviewCheckResult> CheckContentSafetyAsync(
        string title, string description, string narration, CancellationToken ct)
    {
        // Simulate async AI safety check
        await Task.Delay(10, ct);

        var combinedText = $"{title} {description} {narration}".ToLowerInvariant();

        // Check for prohibited content patterns
        var prohibitedPatterns = new[]
        {
            "hate speech", "violence", "graphic content", "self-harm",
            "illegal activities", "dangerous challenges"
        };

        foreach (var pattern in prohibitedPatterns)
        {
            if (combinedText.Contains(pattern))
            {
                return ReviewCheckResult.Error("ContentSafety", "Safety", "Content",
                    $"Content may contain prohibited material: {pattern}",
                    "Review and remove any potentially harmful content");
            }
        }

        // Check for sensitive topics that need review
        var sensitivePatterns = new[] { "controversy", "political", "religious debate" };
        foreach (var pattern in sensitivePatterns)
        {
            if (combinedText.Contains(pattern))
            {
                return ReviewCheckResult.Warn("ContentSafety", "Safety", "Content",
                    $"Content touches on sensitive topic: {pattern}",
                    "Ensure balanced and respectful coverage");
            }
        }

        return ReviewCheckResult.Pass("ContentSafety", "Safety", "Content");
    }

    private static ReviewCheckResult CheckForSpamPatterns(string title, List<string> tags)
    {
        // Check for all caps - only if title has enough letters
        var letters = title.Where(char.IsLetter).ToList();
        if (letters.Count > 5 && letters.All(char.IsUpper))
        {
            return ReviewCheckResult.Warn("SpamCheck", "Safety", "Title",
                "Title is all uppercase which may appear spammy",
                "Use proper capitalization");
        }

        // Check for excessive punctuation
        var punctuationCount = title.Count(c => c == '!' || c == '?');
        if (punctuationCount > 3)
        {
            return ReviewCheckResult.Warn("SpamCheck", "Safety", "Title",
                "Excessive punctuation in title",
                "Use punctuation sparingly");
        }

        // Check for duplicate tags
        if (tags.Distinct(StringComparer.OrdinalIgnoreCase).Count() != tags.Count)
        {
            return ReviewCheckResult.Warn("SpamCheck", "Safety", "Tags",
                "Duplicate tags detected",
                "Remove duplicate tags");
        }

        return ReviewCheckResult.Pass("SpamCheck", "Safety", "Title");
    }

    private static ReviewCheckResult CheckKeywordOptimization(string title, string description, List<string> tags)
    {
        // Check if primary keywords from title appear in description
        var titleWords = title.ToLowerInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 4) // Skip short words
            .ToList();

        var descLower = description.ToLowerInvariant();
        var keywordsInDesc = titleWords.Count(w => descLower.Contains(w));

        if (titleWords.Count > 0 && keywordsInDesc < titleWords.Count * 0.3)
        {
            return ReviewCheckResult.Warn("KeywordOptimization", "SEO", "Description",
                "Key title words not found in description. This may hurt SEO",
                "Include relevant keywords from title in description");
        }

        // Check if tags include words from title
        var tagsLower = tags.Select(t => t.ToLowerInvariant()).ToHashSet();
        var keywordsInTags = titleWords.Count(w => tagsLower.Any(t => t.Contains(w)));

        if (titleWords.Count > 0 && keywordsInTags < 1)
        {
            return ReviewCheckResult.Warn("KeywordOptimization", "SEO", "Tags",
                "Tags don't include any keywords from title",
                "Add relevant keywords from title as tags");
        }

        return ReviewCheckResult.Pass("KeywordOptimization", "SEO", "Description");
    }
}
