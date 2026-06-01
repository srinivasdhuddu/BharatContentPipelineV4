using SharedLibrary.Models.World;

namespace SharedLibrary.Interfaces;

/// <summary>
/// Versioned, content-hashed store for <see cref="WorldState"/> documents.
/// Implementations MUST be append-only: a given (jobId, version) is immutable once written.
/// Writes compute a canonical SHA256 content hash and verify it on read.
/// </summary>
public interface IWorldStateStore
{
    /// <summary>
    /// Persist a new WorldState. The store stamps ContentHash and returns the stored document.
    /// Throws if (JobId, Version) already exists (append-only).
    /// </summary>
    Task<WorldState> SaveAsync(WorldState state, CancellationToken ct = default);

    /// <summary>Load a specific version. Verifies content hash on read.</summary>
    Task<WorldState?> LoadAsync(Guid jobId, int version, CancellationToken ct = default);

    /// <summary>Load the latest (highest version) WorldState for a job, or null if none.</summary>
    Task<WorldState?> LoadLatestAsync(Guid jobId, CancellationToken ct = default);

    /// <summary>List all versions for a job, ascending.</summary>
    Task<IReadOnlyList<int>> ListVersionsAsync(Guid jobId, CancellationToken ct = default);
}
