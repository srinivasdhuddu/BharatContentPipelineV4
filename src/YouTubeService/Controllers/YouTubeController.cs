using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Constants;
using SharedLibrary.Enums;
using SharedLibrary.Models;
using YouTubeService.Models;
using YouTubeService.Services;
using YouTubeService.Utilities;

namespace YouTubeService.Controllers;

[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/[controller]")]
public class YouTubeController : ControllerBase
{
    private readonly IYouTubeUploadService _uploadService;
    private readonly IOrchestratorClient _orchestratorClient;
    private readonly ILogger<YouTubeController> _logger;

    public YouTubeController(
        IYouTubeUploadService uploadService,
        IOrchestratorClient orchestratorClient,
        ILogger<YouTubeController> logger)
    {
        _uploadService = uploadService;
        _orchestratorClient = orchestratorClient;
        _logger = logger;
    }

    /// <summary>
    /// Upload a single video to the appropriate language YouTube channel.
    /// Uses OAuth2 with channel switching via mine=true parameter.
    /// AI disclosure flag is automatically set (YouTube 2026 requirement).
    /// </summary>
    [HttpPost("upload")]
    [ProducesResponseType(typeof(ApiResponse<UploadResult>), 200)]
    [ProducesResponseType(typeof(ApiResponse<UploadResult>), 400)]
    [ProducesResponseType(typeof(ApiResponse<UploadResult>), 500)]
    public async Task<IActionResult> Upload([FromBody] UploadRequest request, CancellationToken ct)
    {
        try
        {
            if (request == null)
                return BadRequest(ApiResponse<UploadResult>.Fail("Request body is required."));

            var result = await _uploadService.UploadVideoAsync(request, ct);
            return Ok(ApiResponse<UploadResult>.Ok(result));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid upload request for {Language}", LogSanitizer.Sanitize(request?.Language));
            return BadRequest(ApiResponse<UploadResult>.Fail(ex.Message));
        }
        catch (FileNotFoundException ex)
        {
            _logger.LogWarning(ex, "File not found for upload: {Language}", LogSanitizer.Sanitize(request?.Language));
            return BadRequest(ApiResponse<UploadResult>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "YouTube upload failed for {Language}", LogSanitizer.Sanitize(request?.Language));
            return StatusCode(500, ApiResponse<UploadResult>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Upload all language variants for a pipeline job with staggered scheduling.
    /// Uses time offsets to avoid coordinated pattern detection:
    /// en(T+0), hi(T+2h), te(T+5h), ta(T+8h), kn(T+11h), ml(T+14h), bn(T+17h), mr(T+20h), gu(T+23h), or(T+26h), pa(T+29h).
    /// Adds +/- 30 min random jitter. Sets privacyStatus "private" with publishAt for auto-publish.
    /// </summary>
    [HttpPost("upload-all-staggered/{jobId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<StaggeredUploadResult>), 200)]
    [ProducesResponseType(typeof(ApiResponse<StaggeredUploadResult>), 400)]
    [ProducesResponseType(typeof(ApiResponse<StaggeredUploadResult>), 404)]
    [ProducesResponseType(typeof(ApiResponse<StaggeredUploadResult>), 500)]
    public async Task<IActionResult> UploadAllStaggered(
        Guid jobId,
        [FromQuery] DateTime? baseTime = null,
        CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("Starting staggered upload for JobId={JobId}", jobId);

            var job = await _orchestratorClient.GetJobAsync(jobId, ct);

            if (job == null)
            {
                return NotFound(ApiResponse<StaggeredUploadResult>.Fail($"Job {jobId} not found."));
            }

            if (job.LanguageVariants.Count == 0)
            {
                return BadRequest(ApiResponse<StaggeredUploadResult>.Fail("Job has no language variants to upload."));
            }

            var result = await _uploadService.UploadAllLanguagesStaggeredAsync(job, baseTime, ct);
            return Ok(ApiResponse<StaggeredUploadResult>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Staggered upload failed for JobId={JobId}", jobId);
            return StatusCode(500, ApiResponse<StaggeredUploadResult>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Get the upload status for all language variants of a pipeline job.
    /// Shows which videos have been uploaded, are pending, or have failed.
    /// </summary>
    [HttpGet("status/{jobId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<UploadStatusResponse>), 200)]
    [ProducesResponseType(typeof(ApiResponse<UploadStatusResponse>), 404)]
    [ProducesResponseType(typeof(ApiResponse<UploadStatusResponse>), 500)]
    public async Task<IActionResult> GetStatus(Guid jobId, CancellationToken ct)
    {
        try
        {
            var job = await _orchestratorClient.GetJobAsync(jobId, ct);

            if (job == null)
            {
                return NotFound(ApiResponse<UploadStatusResponse>.Fail($"Job {jobId} not found."));
            }

            var response = new UploadStatusResponse
            {
                JobId = job.Id,
                JobStatus = job.Status.ToString(),
                TotalLanguages = job.LanguageVariants.Count,
                UploadedCount = job.LanguageVariants.Count(v => v.Status == LanguageVariantStatus.Uploaded),
                PendingCount = job.LanguageVariants.Count(v =>
                    v.Status is LanguageVariantStatus.Pending
                        or LanguageVariantStatus.Approved
                        or LanguageVariantStatus.Uploading),
                FailedCount = job.LanguageVariants.Count(v => v.Status == LanguageVariantStatus.Failed),
                Languages = job.LanguageVariants.Select(v => new LanguageUploadStatusEntry
                {
                    Language = v.Language,
                    LanguageCode = LanguageConstants.ElevenLabsLanguageCodes.TryGetValue(v.Language, out var code)
                        ? code
                        : v.Language.ToString().ToLowerInvariant(),
                    Status = v.Status.ToString(),
                    VideoId = v.YouTubeVideoId,
                    VideoUrl = v.YouTubeUrl,
                    ErrorMessage = v.ErrorMessage
                }).ToList()
            };

            return Ok(ApiResponse<UploadStatusResponse>.Ok(response));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get upload status for JobId={JobId}", jobId);
            return StatusCode(500, ApiResponse<UploadStatusResponse>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Get the scheduled publish times for all languages in a job.
    /// Shows when each channel will publish based on the staggered offset schedule.
    /// </summary>
    [HttpGet("schedule/{jobId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<UploadScheduleResponse>), 200)]
    [ProducesResponseType(typeof(ApiResponse<UploadScheduleResponse>), 404)]
    [ProducesResponseType(typeof(ApiResponse<UploadScheduleResponse>), 500)]
    public async Task<IActionResult> GetSchedule(
        Guid jobId,
        [FromQuery] DateTime? baseTime = null,
        CancellationToken ct = default)
    {
        try
        {
            var job = await _orchestratorClient.GetJobAsync(jobId, ct);

            if (job == null)
            {
                return NotFound(ApiResponse<UploadScheduleResponse>.Fail($"Job {jobId} not found."));
            }

            var effectiveBaseTime = baseTime ?? DateTime.UtcNow;
            var schedule = BuildSchedule(job.Id, effectiveBaseTime);

            return Ok(ApiResponse<UploadScheduleResponse>.Ok(schedule));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get schedule for JobId={JobId}", jobId);
            return StatusCode(500, ApiResponse<UploadScheduleResponse>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Build the upload schedule showing when each language will be published.
    /// </summary>
    private static UploadScheduleResponse BuildSchedule(Guid jobId, DateTime baseTime)
    {
        // Staggered upload time offsets (in hours) for each language
        // en(T+0), hi(T+2h), te(T+5h), ta(T+8h), kn(T+11h), ml(T+14h), bn(T+17h), mr(T+20h), gu(T+23h), or(T+26h), pa(T+29h)
        var languageOffsets = new Dictionary<Language, int>
        {
            { Language.English, 0 },
            { Language.Hindi, 2 },
            { Language.Telugu, 5 },
            { Language.Tamil, 8 },
            { Language.Kannada, 11 },
            { Language.Malayalam, 14 },
            { Language.Bengali, 17 },
            { Language.Marathi, 20 },
            { Language.Gujarati, 23 },
            { Language.Odia, 26 },
            { Language.Punjabi, 29 }
        };

        var response = new UploadScheduleResponse
        {
            JobId = jobId,
            BaseTime = baseTime
        };

        foreach (var language in LanguageConstants.AllLanguages)
        {
            var hourOffset = languageOffsets.TryGetValue(language, out var offset) ? offset : 0;
            var scheduledTime = baseTime.AddHours(hourOffset);

            var languageCode = LanguageConstants.ElevenLabsLanguageCodes.TryGetValue(language, out var code)
                ? code
                : language.ToString().ToLowerInvariant();

            var languageName = LanguageConstants.LanguageDisplayNames.TryGetValue(language, out var name)
                ? name.Split('(')[0].Trim()
                : language.ToString();

            response.Schedule.Add(new LanguageScheduleEntry
            {
                Language = language,
                LanguageCode = languageCode,
                LanguageName = languageName,
                HourOffset = hourOffset,
                ScheduledPublishTimeUtc = scheduledTime
            });
        }

        return response;
    }
}
