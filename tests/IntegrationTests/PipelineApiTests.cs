using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using SharedLibrary.Enums;

namespace IntegrationTests;

/// <summary>
/// Integration tests for Pipeline API endpoints.
/// Tests the new /api/pipeline/* routes that support primary language selection
/// and the /api/approval/* routes for content approval workflow.
/// </summary>
public class PipelineApiTests : IAsyncLifetime
{
    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private readonly JsonSerializerOptions _jsonOptions;

    public PipelineApiTests()
    {
        _baseUrl = Environment.GetEnvironmentVariable("PIPELINE_BASE_URL") ?? "http://localhost:5000";
        _httpClient = new HttpClient
        {
            BaseAddress = new Uri(_baseUrl),
            Timeout = TimeSpan.FromMinutes(5)
        };
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        _httpClient.Dispose();
        return Task.CompletedTask;
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // PIPELINE JOB CREATION TESTS
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Test: Create a new pipeline job with primary language selection.
    /// The new API endpoint /api/pipeline/jobs supports enhanced features.
    /// </summary>
    [Fact]
    public async Task CreateJob_WithPrimaryLanguage_ReturnsAccepted()
    {
        // Arrange
        var request = new CreatePipelineJobRequest
        {
            Topic = "Bhagavad Gita: Chapter 2 - The Yoga of Knowledge",
            Niche = Niche.HinduScriptureLongForm,
            ToneStyle = "Educational, engaging, respectful",
            PrimaryLanguage = Language.Telugu,
            DurationMinutes = 5
        };

        // Act
        var response = await _httpClient.PostAsJsonAsync("/api/pipeline/jobs", request, _jsonOptions);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<CreateJobResponse>>(_jsonOptions);
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.JobId.Should().NotBeEmpty();
        result.Data.Topic.Should().Contain("Bhagavad Gita");
    }

    /// <summary>
    /// Test: Create job with Hindi as primary language.
    /// </summary>
    [Fact]
    public async Task CreateJob_WithHindiPrimary_ReturnsJobId()
    {
        // Arrange
        var request = new CreatePipelineJobRequest
        {
            Topic = "Life of Swami Vivekananda and his teachings",
            Niche = Niche.SocialInspiration,
            PrimaryLanguage = Language.Hindi,
            DurationMinutes = 10
        };

        // Act
        var response = await _httpClient.PostAsJsonAsync("/api/pipeline/jobs", request, _jsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<CreateJobResponse>>(_jsonOptions);
        result!.Data!.JobId.Should().NotBeEmpty();
    }

    /// <summary>
    /// Test: Create job with all niches.
    /// </summary>
    [Theory]
    [InlineData(Niche.HinduPhilosophy)]
    [InlineData(Niche.VedasAndUpanishads)]
    [InlineData(Niche.IndianHistory)]
    [InlineData(Niche.MoralStories)]
    [InlineData(Niche.TechForBharat)]
    [InlineData(Niche.HinduScriptureLongForm)]
    [InlineData(Niche.SocialInspiration)]
    [InlineData(Niche.IndianCulture)]
    public async Task CreateJob_WithEachNiche_Succeeds(Niche niche)
    {
        // Arrange
        var request = new CreatePipelineJobRequest
        {
            Topic = $"Test topic for {niche} niche",
            Niche = niche,
            PrimaryLanguage = Language.Telugu,
            DurationMinutes = 5
        };

        // Act
        var response = await _httpClient.PostAsJsonAsync("/api/pipeline/jobs", request, _jsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue($"Should create job for niche {niche}");
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // PIPELINE JOB RETRIEVAL TESTS
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Test: Get job details with per-language stage tracking.
    /// </summary>
    [Fact]
    public async Task GetJobDetail_AfterCreation_ReturnsDetailedStatus()
    {
        // Arrange - Create a job first
        var createRequest = new CreatePipelineJobRequest
        {
            Topic = "Test job for detail retrieval",
            Niche = Niche.MoralStories,
            PrimaryLanguage = Language.Telugu,
            DurationMinutes = 5
        };

        var createResponse = await _httpClient.PostAsJsonAsync("/api/pipeline/jobs", createRequest, _jsonOptions);
        createResponse.IsSuccessStatusCode.Should().BeTrue();
        
        var createResult = await createResponse.Content.ReadFromJsonAsync<ApiResponse<CreateJobResponse>>(_jsonOptions);
        var jobId = createResult!.Data!.JobId;

        // Act
        var response = await _httpClient.GetAsync($"/api/pipeline/jobs/{jobId}");

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<JobDetailResponse>>(_jsonOptions);
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.JobId.Should().Be(jobId);
        result.Data.Topic.Should().Contain("Test job");
    }

    /// <summary>
    /// Test: List all jobs with pagination.
    /// </summary>
    [Fact]
    public async Task ListJobs_ReturnsJobList()
    {
        // Act
        var response = await _httpClient.GetAsync("/api/pipeline/jobs?page=1&pageSize=10");

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<List<JobDetailResponse>>>(_jsonOptions);
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
    }

    /// <summary>
    /// Test: Get non-existent job returns 404.
    /// </summary>
    [Fact]
    public async Task GetJobDetail_NonExistentJob_ReturnsNotFound()
    {
        // Act
        var response = await _httpClient.GetAsync($"/api/pipeline/jobs/{Guid.NewGuid()}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // STATS API TESTS
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Test: Dashboard stats endpoint returns statistics.
    /// </summary>
    [Fact]
    public async Task GetDashboardStats_ReturnsStats()
    {
        // Act
        var response = await _httpClient.GetAsync("/api/stats/dashboard");

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        
        var result = await response.Content.ReadFromJsonAsync<DashboardStatsResponse>(_jsonOptions);
        result.Should().NotBeNull();
        result!.TotalJobs.Should().BeGreaterThanOrEqualTo(0);
    }

    /// <summary>
    /// Test: Weekly activity endpoint returns activity data.
    /// </summary>
    [Fact]
    public async Task GetWeeklyActivity_ReturnsActivityData()
    {
        // Act
        var response = await _httpClient.GetAsync("/api/stats/weekly-activity");

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        
        var result = await response.Content.ReadFromJsonAsync<WeeklyActivityResponse>(_jsonOptions);
        result.Should().NotBeNull();
        result!.Days.Should().HaveCount(7);
        result.ScriptsCreated.Should().HaveCount(7);
        result.VideosPublished.Should().HaveCount(7);
    }

    /// <summary>
    /// Test: Recent jobs endpoint returns list.
    /// </summary>
    [Fact]
    public async Task GetRecentJobs_ReturnsJobList()
    {
        // Act
        var response = await _httpClient.GetAsync("/api/stats/recent-jobs?limit=5");

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        
        var result = await response.Content.ReadFromJsonAsync<List<RecentJobDto>>(_jsonOptions);
        result.Should().NotBeNull();
        result!.Count.Should().BeLessThanOrEqualTo(5);
    }

    /// <summary>
    /// Test: Services health endpoint returns service status.
    /// </summary>
    [Fact]
    public async Task GetServicesHealth_ReturnsHealthStatus()
    {
        // Act
        var response = await _httpClient.GetAsync("/api/stats/services-health");

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        
        var result = await response.Content.ReadFromJsonAsync<ServicesHealthResponse>(_jsonOptions);
        result.Should().NotBeNull();
        result!.Services.Should().NotBeEmpty();
        result.Services.Count.Should().BeGreaterThanOrEqualTo(5); // V3: 12+ services (was 5 in V2 legacy)
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // ORCHESTRATOR API TESTS (Legacy endpoints)
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Test: Legacy orchestrator jobs endpoint still works.
    /// </summary>
    [Fact]
    public async Task ListJobs_LegacyEndpoint_ReturnsJobs()
    {
        // Act
        var response = await _httpClient.GetAsync("/api/orchestrator/jobs?page=1&pageSize=10");

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // APPROVAL API TESTS
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Test: Primary approval endpoint returns appropriate response.
    /// </summary>
    [Fact(Skip = "Requires job in review state")]
    public async Task ApprovePrimaryLanguage_ValidJob_Succeeds()
    {
        // This test requires a job that has reached the review stage
        // Arrange - Would need a job ID in review state
        var jobId = Guid.NewGuid(); // Replace with actual job ID
        var request = new PrimaryApprovalRequest
        {
            Approved = true,
            TriggerSecondaryLanguages = true,
            ReviewDurationSeconds = 120
        };

        // Act
        var response = await _httpClient.PostAsJsonAsync(
            $"/api/approval/jobs/{jobId}/primary/approve", 
            request, 
            _jsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
    }
}

// ═══════════════════════════════════════════════════════════════════════════════════════════════
// REQUEST/RESPONSE DTOs
// ═══════════════════════════════════════════════════════════════════════════════════════════════

public class CreatePipelineJobRequest
{
    public string Topic { get; set; } = string.Empty;
    public Niche Niche { get; set; }
    public string? ToneStyle { get; set; }
    public Language PrimaryLanguage { get; set; } = Language.Telugu;
    public int? DurationMinutes { get; set; } = 5;
}

public class CreateJobResponse
{
    public Guid JobId { get; set; }
    public string Topic { get; set; } = string.Empty;
    public int LanguageCount { get; set; }
    public DurationEstimate? Estimates { get; set; }
}

public class DurationEstimate
{
    public int DurationMinutes { get; set; }
    public int EstimatedWordCount { get; set; }
    public int EstimatedSceneCount { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public int EstimatedProcessingMinutes { get; set; }
}

public class JobDetailResponse
{
    public Guid JobId { get; set; }
    public string Topic { get; set; } = string.Empty;
    public Niche Niche { get; set; }
    public string? ToneStyle { get; set; }
    public JobStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int OverallProgressPercent { get; set; }
    public decimal TotalEstimatedCostUsd { get; set; }
    public decimal TotalActualCostUsd { get; set; }
    public int TotalHumanActions { get; set; }
}

public class PrimaryApprovalRequest
{
    public bool Approved { get; set; }
    public string? RejectionNote { get; set; }
    public bool TriggerSecondaryLanguages { get; set; } = false;
    public int? ReviewDurationSeconds { get; set; }
}

public class DashboardStatsResponse
{
    public int TotalJobs { get; set; }
    public int PendingJobs { get; set; }
    public int ActiveJobs { get; set; }
    public int CompletedJobs { get; set; }
    public int FailedJobs { get; set; }
    public int AwaitingApproval { get; set; }
    public int TotalVideosPublished { get; set; }
    public decimal SuccessRate { get; set; }
    public List<int> WeeklyScriptsCreated { get; set; } = [];
    public List<int> WeeklyVideosPublished { get; set; } = [];
    public DateTime LastUpdatedAt { get; set; }
}

public class WeeklyActivityResponse
{
    public List<string> Days { get; set; } = [];
    public List<int> ScriptsCreated { get; set; } = [];
    public List<int> VideosPublished { get; set; } = [];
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
