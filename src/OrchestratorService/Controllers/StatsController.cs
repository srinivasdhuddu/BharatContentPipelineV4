using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.Models;
using SharedLibrary.Models.Database;
using SharedLibrary.Enums;

namespace OrchestratorService.Controllers;

[Authorize(Roles = BharatRoles.ViewerOrAbove)]
[ApiController]
[Route("api/[controller]")]
public class StatsController : ControllerBase
{
    private readonly PipelineDbContext _db;
    private readonly ILogger<StatsController> _logger;

    public StatsController(PipelineDbContext db, ILogger<StatsController> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <summary>
    /// Get dashboard statistics including job counts, success rate, and activity metrics.
    /// </summary>
    [HttpGet("dashboard")]
    [ProducesResponseType(typeof(DashboardStatsResponse), 200)]
    public async Task<IActionResult> GetDashboardStats(CancellationToken ct)
    {
        // Use new LanguageJobs table for stats
        var jobs = await _db.Jobs.Include(j => j.LanguageVariants).ToListAsync(ct);
        var languageJobs = await _db.LanguageJobs.Include(lj => lj.Job).ToListAsync(ct);
        
        var totalJobs = jobs.Count;
        
        // Count jobs by their language job statuses
        var pendingJobs = jobs.Count(j => !languageJobs.Any(lj => lj.JobId == j.Id) || 
            languageJobs.Where(lj => lj.JobId == j.Id).All(lj => lj.ScriptStatus == StageStatus.Pending));
        
        // Active = has at least one language job processing
        var activeJobs = jobs.Count(j => languageJobs.Any(lj => lj.JobId == j.Id && (
            lj.ScriptStatus == StageStatus.Processing ||
            lj.TranslationStatus == StageStatus.Processing ||
            lj.VoiceStatus == StageStatus.Processing ||
            lj.VideoStatus == StageStatus.Processing ||
            lj.UploadStatus == StageStatus.Processing)));
        
        // Completed = ALL language jobs have upload completed
        var completedJobs = jobs.Count(j => {
            var jobLangs = languageJobs.Where(lj => lj.JobId == j.Id).ToList();
            return jobLangs.Count > 0 && jobLangs.All(lj => lj.UploadStatus == StageStatus.Completed);
        });
        
        // Failed = any language job has any stage failed
        var failedJobs = jobs.Count(j => languageJobs.Any(lj => lj.JobId == j.Id && (
            lj.ScriptStatus == StageStatus.Failed ||
            lj.TranslationStatus == StageStatus.Failed ||
            lj.VoiceStatus == StageStatus.Failed ||
            lj.VideoStatus == StageStatus.Failed)));
        
        // Awaiting approval = video complete but review pending/awaiting edit, not approved
        var awaitingApproval = languageJobs.Count(lj => 
            lj.VideoStatus == StageStatus.Completed && 
            !lj.IsApprovedForUpload &&
            (lj.ReviewStatus == StageStatus.Pending || lj.ReviewStatus == StageStatus.AwaitingEdit));
        
        // Videos LIVE on YouTube = actually uploaded (UploadStatus == Completed)
        var totalVideosPublished = languageJobs.Count(lj => lj.UploadStatus == StageStatus.Completed);
        
        // Total videos generated (VideoStatus == Completed)
        var totalVideosGenerated = languageJobs.Count(lj => lj.VideoStatus == StageStatus.Completed);
        
        // Calculate success rate (last 30 days)
        var last30Days = DateTime.UtcNow.AddDays(-30);
        var recentLanguageJobs = languageJobs.Where(lj => lj.CreatedAt >= last30Days).ToList();
        var recentCompleted = recentLanguageJobs.Count(lj => lj.UploadStatus == StageStatus.Completed);
        var recentFailed = recentLanguageJobs.Count(lj => 
            lj.ScriptStatus == StageStatus.Failed ||
            lj.TranslationStatus == StageStatus.Failed ||
            lj.VoiceStatus == StageStatus.Failed ||
            lj.VideoStatus == StageStatus.Failed);
        var recentTotal = recentCompleted + recentFailed;
        var successRate = recentTotal > 0 ? (decimal)recentCompleted / recentTotal * 100 : 0;
        
        // Weekly activity (last 7 days)
        var weeklyData = await GetWeeklyActivityAsync(ct);
        
        // Jobs by niche
        var jobsByNiche = jobs
            .GroupBy(j => j.Niche)
            .Select(g => new NicheCount { Niche = g.Key, Count = g.Count() })
            .ToList();
        
        // Videos by language (from LanguageJobs where video is completed)
        var videosByLanguage = languageJobs
            .Where(lj => lj.VideoStatus == StageStatus.Completed)
            .GroupBy(lj => lj.Language)
            .Select(g => new LanguageCount { Language = g.Key, Count = g.Count() })
            .ToList();
        
        // Recent activity
        var recentActivity = await _db.ActivityLogs
            .OrderByDescending(a => a.CreatedAt)
            .Take(10)
            .Select(a => new ActivityLogDto
            {
                Id = a.Id,
                JobId = a.JobId,
                ActivityType = a.ActivityType,
                Description = a.Description,
                CreatedAt = a.CreatedAt
            })
            .ToListAsync(ct);

        return Ok(new DashboardStatsResponse
        {
            TotalJobs = totalJobs,
            PendingJobs = pendingJobs,
            ActiveJobs = activeJobs,
            CompletedJobs = completedJobs,
            FailedJobs = failedJobs,
            AwaitingApproval = awaitingApproval,
            TotalVideosPublished = totalVideosPublished,  // Only uploaded to YouTube
            TotalVideosGenerated = totalVideosGenerated,  // Generated but not necessarily uploaded
            SuccessRate = Math.Round(successRate, 1),
            WeeklyScriptsCreated = weeklyData.ScriptsCreated,
            WeeklyVideosPublished = weeklyData.VideosPublished,
            JobsByNiche = jobsByNiche,
            VideosByLanguage = videosByLanguage,
            RecentActivity = recentActivity,
            LastUpdatedAt = DateTime.UtcNow
        });
    }

    /// <summary>
    /// Get weekly activity data for charts.
    /// </summary>
    [HttpGet("weekly-activity")]
    [ProducesResponseType(typeof(WeeklyActivityResponse), 200)]
    public async Task<IActionResult> GetWeeklyActivity(CancellationToken ct)
    {
        var data = await GetWeeklyActivityAsync(ct);
        return Ok(data);
    }

    /// <summary>
    /// Get recent jobs with pagination.
    /// </summary>
    [HttpGet("recent-jobs")]
    [ProducesResponseType(typeof(List<RecentJobDto>), 200)]
    public async Task<IActionResult> GetRecentJobs([FromQuery] int limit = 10, CancellationToken ct = default)
    {
        var jobs = await _db.Jobs
            .Include(j => j.LanguageVariants)
            .OrderByDescending(j => j.CreatedAt)
            .Take(limit)
            .Select(j => new RecentJobDto
            {
                Id = j.Id,
                Topic = j.Topic,
                Niche = j.Niche,
                Status = j.Status,
                CreatedAt = j.CreatedAt,
                UpdatedAt = j.UpdatedAt,
                VariantCount = j.LanguageVariants.Count,
                CompletedVariants = j.LanguageVariants.Count(v => v.YouTubeVideoId != null)
            })
            .ToListAsync(ct);

        return Ok(jobs);
    }

    /// <summary>
    /// Get activity logs with optional filtering.
    /// </summary>
    [HttpGet("activity")]
    [ProducesResponseType(typeof(List<ActivityLogDto>), 200)]
    public async Task<IActionResult> GetActivityLogs(
        [FromQuery] Guid? jobId = null,
        [FromQuery] string? activityType = null,
        [FromQuery] int limit = 50,
        CancellationToken ct = default)
    {
        var query = _db.ActivityLogs.AsQueryable();
        
        if (jobId.HasValue)
            query = query.Where(a => a.JobId == jobId.Value);
        
        if (!string.IsNullOrEmpty(activityType))
            query = query.Where(a => a.ActivityType == activityType);
        
        var logs = await query
            .OrderByDescending(a => a.CreatedAt)
            .Take(limit)
            .Select(a => new ActivityLogDto
            {
                Id = a.Id,
                JobId = a.JobId,
                ActivityType = a.ActivityType,
                Description = a.Description,
                CreatedAt = a.CreatedAt
            })
            .ToListAsync(ct);

        return Ok(logs);
    }

    /// <summary>
    /// Get health status of all microservices in the pipeline.
    /// </summary>
    [HttpGet("services-health")]
    [ProducesResponseType(typeof(ServicesHealthResponse), 200)]
    public async Task<IActionResult> GetServicesHealth(CancellationToken ct)
    {
        var httpClientFactory = HttpContext.RequestServices.GetService<IHttpClientFactory>();
        var services = new List<ServiceHealthStatus>();

        // Define all services with their health endpoints.
        // NOTE: Order is preserved in the UI sidebar — keep the pipeline-stage order.
        // Keys MUST match docker-compose service names (DNS resolution inside the network).
        var serviceEndpoints = new Dictionary<string, string>
        {
            { "Script Service",         "http://scriptservice:8080/health" },
            { "Translation Service",    "http://translationservice:8080/health" },
            { "Voice Service",          "http://voiceservice:8080/health" },
            { "Style Service",          "http://styleservice:8080/health" },
            { "Scene Intelligence",     "http://sceneintelligenceservice:8080/health" },
            { "Asset Factory",          "http://assetfactoryservice:8080/health" },
            { "Timeline Service",       "http://timelineservice:8080/health" },
            { "Cinematic Render",       "http://cinematicrenderservice:8080/health" },
            { "BGM Service",            "http://bgmservice:8080/health" },
            { "Content Service",        "http://contentservice:8080/health" },
            { "YouTube Service",        "http://youtubeservice:8080/health" }
        };

        foreach (var (serviceName, healthUrl) in serviceEndpoints)
        {
            var status = new ServiceHealthStatus { Name = serviceName };
            try
            {
                if (httpClientFactory != null)
                {
                    using var client = httpClientFactory.CreateClient();
                    client.Timeout = TimeSpan.FromSeconds(5);
                    var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                    var response = await client.GetAsync(healthUrl, ct);
                    stopwatch.Stop();
                    status.Online = response.IsSuccessStatusCode;
                    status.ResponseTimeMs = (int)stopwatch.ElapsedMilliseconds;
                }
                else
                {
                    // IHttpClientFactory not available - cannot determine health status
                    _logger.LogWarning("IHttpClientFactory not available for health check of {ServiceName}", serviceName);
                    status.Online = false;
                    status.Error = "Health check unavailable - HTTP client factory not configured";
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Health check failed for {ServiceName}", serviceName);
                status.Online = false;
                status.Error = ex.Message;
            }
            services.Add(status);
        }

        return Ok(new ServicesHealthResponse
        {
            Services = services,
            CheckedAt = DateTime.UtcNow
        });
    }

    private async Task<WeeklyActivityResponse> GetWeeklyActivityAsync(CancellationToken ct)
    {
        var sevenDaysAgo = DateTime.UtcNow.AddDays(-7);
        var dayNames = new[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
        
        // Initialize arrays with zeros
        var scriptsCreated = new int[7];
        var videosPublished = new int[7];
        
        // Get jobs created in last 7 days
        var recentJobs = await _db.Jobs
            .Where(j => j.CreatedAt >= sevenDaysAgo)
            .ToListAsync(ct);
        
        foreach (var job in recentJobs)
        {
            var dayIndex = (int)job.CreatedAt.DayOfWeek;
            scriptsCreated[dayIndex]++;
        }
        
        // Get videos published in last 7 days
        var recentVariants = await _db.Variants
            .Where(v => v.YouTubeVideoId != null && v.UpdatedAt >= sevenDaysAgo)
            .ToListAsync(ct);
        
        foreach (var variant in recentVariants)
        {
            var dayIndex = (int)variant.UpdatedAt.DayOfWeek;
            videosPublished[dayIndex]++;
        }
        
        // Reorder to start from Monday (shift Sunday to end)
        var mondayFirstScripts = scriptsCreated.Skip(1).Concat(scriptsCreated.Take(1)).ToArray();
        var mondayFirstVideos = videosPublished.Skip(1).Concat(videosPublished.Take(1)).ToArray();
        var mondayFirstDays = new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
        
        return new WeeklyActivityResponse
        {
            Days = mondayFirstDays.ToList(),
            ScriptsCreated = mondayFirstScripts.ToList(),
            VideosPublished = mondayFirstVideos.ToList()
        };
    }
}

// ── DTOs ────────────────────────────────────────────────────────────────────────

public class DashboardStatsResponse
{
    public int TotalJobs { get; set; }
    public int PendingJobs { get; set; }
    public int ActiveJobs { get; set; }
    public int CompletedJobs { get; set; }
    public int FailedJobs { get; set; }
    public int AwaitingApproval { get; set; }
    public int TotalVideosPublished { get; set; }  // Uploaded to YouTube
    public int TotalVideosGenerated { get; set; }  // Generated but may not be uploaded
    public decimal SuccessRate { get; set; }
    public List<int> WeeklyScriptsCreated { get; set; } = [];
    public List<int> WeeklyVideosPublished { get; set; } = [];
    public List<NicheCount> JobsByNiche { get; set; } = [];
    public List<LanguageCount> VideosByLanguage { get; set; } = [];
    public List<ActivityLogDto> RecentActivity { get; set; } = [];
    public DateTime LastUpdatedAt { get; set; }
}

public class WeeklyActivityResponse
{
    public List<string> Days { get; set; } = [];
    public List<int> ScriptsCreated { get; set; } = [];
    public List<int> VideosPublished { get; set; } = [];
}

public class NicheCount
{
    public Niche Niche { get; set; }
    public int Count { get; set; }
}

public class LanguageCount
{
    public Language Language { get; set; }
    public int Count { get; set; }
}

public class RecentJobDto
{
    public Guid Id { get; set; }
    public string Topic { get; set; } = string.Empty;
    public Niche Niche { get; set; }
    public JobStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int VariantCount { get; set; }
    public int CompletedVariants { get; set; }
}

public class ActivityLogDto
{
    public long Id { get; set; }
    public Guid? JobId { get; set; }
    public string ActivityType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class ServicesHealthResponse
{
    public List<ServiceHealthStatus> Services { get; set; } = [];
    public DateTime CheckedAt { get; set; }
}

public class ServiceHealthStatus
{
    public string Name { get; set; } = string.Empty;
    public bool Online { get; set; }
    public int ResponseTimeMs { get; set; }
    public string? Error { get; set; }
}
