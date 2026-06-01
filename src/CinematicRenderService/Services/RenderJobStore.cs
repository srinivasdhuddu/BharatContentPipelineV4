using System.Collections.Concurrent;

namespace CinematicRenderService.Services;

public enum RenderStatus { Queued = 0, Running = 1, Succeeded = 2, Failed = 3 }

public sealed record RenderJob(
    Guid Id,
    Guid SourceJobId,
    RenderStatus Status,
    string? OutputPath,
    string? Error,
    double DurationSec,
    TimeSpan Elapsed,
    DateTime CreatedAt,
    DateTime? CompletedAt);

public interface IRenderJobStore
{
    RenderJob Create(Guid sourceJobId);
    RenderJob Update(Guid id, Func<RenderJob, RenderJob> mutate);
    RenderJob? Get(Guid id);
    IReadOnlyList<RenderJob> All();
}

public sealed class InMemoryRenderJobStore : IRenderJobStore
{
    private readonly ConcurrentDictionary<Guid, RenderJob> _jobs = new();

    public RenderJob Create(Guid sourceJobId)
    {
        var job = new RenderJob(Guid.NewGuid(), sourceJobId, RenderStatus.Queued,
            null, null, 0, TimeSpan.Zero, DateTime.UtcNow, null);
        _jobs[job.Id] = job;
        return job;
    }

    public RenderJob Update(Guid id, Func<RenderJob, RenderJob> mutate)
    {
        return _jobs.AddOrUpdate(id,
            _ => throw new KeyNotFoundException(id.ToString()),
            (_, existing) => mutate(existing));
    }

    public RenderJob? Get(Guid id) => _jobs.TryGetValue(id, out var j) ? j : null;
    public IReadOnlyList<RenderJob> All() => _jobs.Values.OrderByDescending(j => j.CreatedAt).ToList();
}
