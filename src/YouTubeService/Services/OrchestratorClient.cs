using System.Text.Json;
using SharedLibrary.DTOs;
using SharedLibrary.Models;

namespace YouTubeService.Services;

/// <summary>
/// HTTP client for communicating with the OrchestratorService to fetch job data.
/// </summary>
public class OrchestratorClient : IOrchestratorClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<OrchestratorClient> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public OrchestratorClient(HttpClient httpClient, ILogger<OrchestratorClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<PipelineJob?> GetJobAsync(Guid jobId, CancellationToken ct = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"api/orchestrator/jobs/{jobId}", ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Failed to fetch job {JobId} from OrchestratorService. Status: {StatusCode}",
                    jobId, response.StatusCode);
                return null;
            }

            var content = await response.Content.ReadAsStringAsync(ct);
            var apiResponse = JsonSerializer.Deserialize<ApiResponseWrapper<JobStatusResponse>>(content, JsonOptions);

            if (apiResponse?.Data is null)
            {
                _logger.LogWarning("Empty response when fetching job {JobId}", jobId);
                return null;
            }

            // Map JobStatusResponse to PipelineJob
            return MapToJob(apiResponse.Data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching job {JobId} from OrchestratorService", jobId);
            return null;
        }
    }

    private static PipelineJob MapToJob(JobStatusResponse response)
    {
        var job = new PipelineJob
        {
            Id = response.JobId,
            Topic = response.Topic,
            Niche = response.Niche,
            Status = response.Status,
            ErrorMessage = response.Error,
            CreatedAt = response.Created,
            UpdatedAt = response.Updated
        };

        foreach (var v in response.Variants)
        {
            job.LanguageVariants.Add(new LanguageVariant
            {
                JobId = response.JobId,
                Language = v.Language,
                Status = Enum.TryParse<LanguageVariantStatus>(v.StatusName, out var status)
                    ? status
                    : LanguageVariantStatus.Pending,
                VideoFilePath = v.VideoFilePath,
                YouTubeVideoId = ExtractVideoId(v.YouTubeUrl),
                ErrorMessage = v.Error
            });
        }

        return job;
    }

    private static string? ExtractVideoId(string? url)
    {
        if (string.IsNullOrEmpty(url)) return null;

        try
        {
            // YouTube URL format: https://www.youtube.com/watch?v=VIDEO_ID
            var uri = new Uri(url);
            var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
            return query["v"];
        }
        catch (UriFormatException)
        {
            // URL is malformed, return null
            return null;
        }
    }

    /// <summary>
    /// Wrapper for API responses from OrchestratorService.
    /// </summary>
    private class ApiResponseWrapper<T>
    {
        public bool Success { get; set; }
        public T? Data { get; set; }
        public string? Error { get; set; }
    }
}
