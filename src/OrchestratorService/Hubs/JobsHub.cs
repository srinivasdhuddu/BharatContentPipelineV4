// UX.A.8 — SignalR hub fanning out four event families to the Angular client.
//
// Wired in `Program.cs` via `app.MapHub<JobsHub>("/hubs/jobs");` (registration
// added by UX.A.8). The four `Send*` methods are invoked by RabbitMQ message
// handlers (RM.0+) and by the orchestrator state machine when transitions occur.
//
// The client surface (`JobStateChanged`, `AssetGenerated`, `RenderProgress`,
// `AuditCompleted`) matches `client/src/app/core/realtime/jobs-realtime.service.ts`.
using Microsoft.AspNetCore.SignalR;

namespace OrchestratorService.Hubs;

public sealed class JobsHub : Hub
{
    /// <summary>Connect-time hook so clients can join job-specific groups for filtered feeds.</summary>
    public Task SubscribeToJob(string jobId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, JobGroup(jobId));

    public Task UnsubscribeFromJob(string jobId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, JobGroup(jobId));

    internal static string JobGroup(string jobId) => $"job:{jobId}";
}

/// <summary>Server-side facade so non-Hub services can publish without a hub-context dance.</summary>
public interface IJobsRealtimePublisher
{
    Task JobStateChangedAsync(string jobId, string fromState, string toState, CancellationToken ct = default);
    Task AssetGeneratedAsync(string jobId, string assetKind, string path, CancellationToken ct = default);
    Task RenderProgressAsync(string jobId, string language, int percent, CancellationToken ct = default);
    Task AuditCompletedAsync(string jobId, string verdict, CancellationToken ct = default);
}

public sealed class JobsRealtimePublisher : IJobsRealtimePublisher
{
    private readonly IHubContext<JobsHub> _hub;
    public JobsRealtimePublisher(IHubContext<JobsHub> hub) => _hub = hub;

    public Task JobStateChangedAsync(string jobId, string fromState, string toState, CancellationToken ct = default) =>
        _hub.Clients.Group(JobsHub.JobGroup(jobId)).SendAsync(
            "JobStateChanged",
            new { jobId, fromState, toState, at = DateTimeOffset.UtcNow.ToString("O") },
            ct);

    public Task AssetGeneratedAsync(string jobId, string assetKind, string path, CancellationToken ct = default) =>
        _hub.Clients.Group(JobsHub.JobGroup(jobId)).SendAsync(
            "AssetGenerated",
            new { jobId, assetKind, path, at = DateTimeOffset.UtcNow.ToString("O") },
            ct);

    public Task RenderProgressAsync(string jobId, string language, int percent, CancellationToken ct = default) =>
        _hub.Clients.Group(JobsHub.JobGroup(jobId)).SendAsync(
            "RenderProgress",
            new { jobId, language, percent, at = DateTimeOffset.UtcNow.ToString("O") },
            ct);

    public Task AuditCompletedAsync(string jobId, string verdict, CancellationToken ct = default) =>
        _hub.Clients.Group(JobsHub.JobGroup(jobId)).SendAsync(
            "AuditCompleted",
            new { jobId, verdict, at = DateTimeOffset.UtcNow.ToString("O") },
            ct);
}
