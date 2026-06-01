using SharedLibrary.DTOs;
using SharedLibrary.Models;

namespace OrchestratorService.Services;

public interface IPipelineOrchestrator
{
    /// <summary>Start a new pipeline job. Returns the job ID.</summary>
    Task<Guid> StartJobAsync(CreateJobRequest request, CancellationToken ct = default);

    /// <summary>Get the current status of a job.</summary>
    Task<JobStatusResponse?> GetStatusAsync(Guid jobId, CancellationToken ct = default);

    /// <summary>List all jobs (paginated).</summary>
    Task<List<JobStatusResponse>> ListJobsAsync(int page = 1, int pageSize = 20,
        CancellationToken ct = default);

    /// <summary>Approve or reject a job for YouTube upload.</summary>
    Task ApproveAsync(Guid jobId, ApprovalRequest request, CancellationToken ct = default);

    /// <summary>Background method: run the full pipeline for a job.</summary>
    Task RunPipelineAsync(Guid jobId, CancellationToken ct = default);

    /// <summary>Background method: upload all approved language variants to YouTube.</summary>
    Task UploadApprovedVariantsAsync(Guid jobId, CancellationToken ct = default);
}
