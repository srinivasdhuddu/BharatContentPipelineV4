using SharedLibrary.Models;

namespace YouTubeService.Services;

/// <summary>
/// HTTP client for communicating with the OrchestratorService to fetch job data.
/// </summary>
public interface IOrchestratorClient
{
    /// <summary>
    /// Get a pipeline job by ID from the OrchestratorService.
    /// </summary>
    Task<PipelineJob?> GetJobAsync(Guid jobId, CancellationToken ct = default);
}
