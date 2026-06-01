// VL.cog.feedback — Innovation 4.1: EF impl of the Replay Vault.

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.Intelligence.VideoLab;

namespace OrchestratorService.Services;

public sealed class EfJobCognitivePlanStore : IJobCognitivePlanStore
{
    private readonly PipelineDbContext _db;

    public EfJobCognitivePlanStore(PipelineDbContext db)
        => _db = db ?? throw new ArgumentNullException(nameof(db));

    /// <inheritdoc />
    public async Task SaveAsync(JobCognitivePlanSnapshot snapshot, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var existing = await _db.JobCognitivePlans
            .FirstOrDefaultAsync(x => x.JobId == snapshot.JobId, ct)
            .ConfigureAwait(false);

        if (existing is null)
        {
            _db.JobCognitivePlans.Add(JobCognitivePlanEntity.FromSnapshot(snapshot));
        }
        else
        {
            var fresh = JobCognitivePlanEntity.FromSnapshot(snapshot);
            existing.ScriptHash            = fresh.ScriptHash;
            existing.Intent                = fresh.Intent;
            existing.PredictedEtaP50Ms     = fresh.PredictedEtaP50Ms;
            existing.TotalSceneCount       = fresh.TotalSceneCount;
            existing.BlenderSceneCount     = fresh.BlenderSceneCount;
            existing.AsyncWorkerSceneCount = fresh.AsyncWorkerSceneCount;
            existing.FallbackSceneCount    = fresh.FallbackSceneCount;
            existing.TotalAssetSlots       = fresh.TotalAssetSlots;
            existing.ReuseCount            = fresh.ReuseCount;
            existing.RegenerateCount       = fresh.RegenerateCount;
            existing.EnginesPlanned        = fresh.EnginesPlanned;
            existing.PlannedAtUtc          = fresh.PlannedAtUtc;
            existing.Fingerprint           = fresh.Fingerprint;
        }

        await _db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<JobCognitivePlanSnapshot?> GetAsync(Guid jobId, CancellationToken ct = default)
    {
        var row = await _db.JobCognitivePlans
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.JobId == jobId, ct)
            .ConfigureAwait(false);
        return row?.ToSnapshot();
    }
}
