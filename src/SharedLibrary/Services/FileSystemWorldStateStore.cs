using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Interfaces;
using SharedLibrary.Models.World;

namespace SharedLibrary.Services;

/// <summary>
/// Filesystem-backed, append-only implementation of <see cref="IWorldStateStore"/>.
/// Writes canonical JSON under <c>{Root}/worldstate/{jobId}/{version}.json</c>.
///
/// Canonicalization rules (must stay deterministic — hashes depend on this):
///   * Property ordering follows the record's declared order (System.Text.Json default).
///   * Enums serialized as strings.
///   * Indentation disabled when hashing; pretty on disk is OPTIONAL and separate.
///   * Null layers ARE included as nulls (kept, so downstream diffs see "not yet computed").
/// </summary>
public sealed class FileSystemWorldStateStore : IWorldStateStore
{
    private readonly string _root;
    private static readonly JsonSerializerOptions CanonicalJson = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly JsonSerializerOptions PrettyJson = new(CanonicalJson)
    {
        WriteIndented = true
    };

    public FileSystemWorldStateStore(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
            throw new ArgumentException("rootPath is required", nameof(rootPath));
        _root = rootPath;
        Directory.CreateDirectory(JobsRoot());
    }

    // ── Public API ──────────────────────────────────────────────────────────

    public async Task<WorldState> SaveAsync(WorldState state, CancellationToken ct = default)
    {
        if (state is null) throw new ArgumentNullException(nameof(state));
        if (state.Version < 1) throw new ArgumentException("Version must be >= 1", nameof(state));

        var dir = JobDir(state.JobId);
        Directory.CreateDirectory(dir);

        var path = VersionPath(state.JobId, state.Version);
        if (File.Exists(path))
            throw new InvalidOperationException(
                $"WorldState {state.JobId} v{state.Version} already exists (append-only).");

        // Compute content hash over the record with ContentHash blanked out.
        var stamped = state with { ContentHash = ComputeContentHash(state) };

        // Write pretty JSON for humans; hash is independent of indentation.
        var bytes = JsonSerializer.SerializeToUtf8Bytes(stamped, PrettyJson);
        await File.WriteAllBytesAsync(path, bytes, ct).ConfigureAwait(false);
        return stamped;
    }

    public async Task<WorldState?> LoadAsync(Guid jobId, int version, CancellationToken ct = default)
    {
        var path = VersionPath(jobId, version);
        if (!File.Exists(path)) return null;

        await using var fs = File.OpenRead(path);
        var state = await JsonSerializer.DeserializeAsync<WorldState>(fs, CanonicalJson, ct)
                        .ConfigureAwait(false);
        if (state is null) return null;

        var expected = ComputeContentHash(state);
        if (!string.Equals(expected, state.ContentHash, StringComparison.Ordinal))
            throw new InvalidDataException(
                $"WorldState {jobId} v{version} content hash mismatch (got {state.ContentHash}, expected {expected}).");

        return state;
    }

    public Task<WorldState?> LoadLatestAsync(Guid jobId, CancellationToken ct = default)
    {
        var dir = JobDir(jobId);
        if (!Directory.Exists(dir)) return Task.FromResult<WorldState?>(null);

        var latest = EnumerateVersions(dir).DefaultIfEmpty(-1).Max();
        return latest < 1 ? Task.FromResult<WorldState?>(null) : LoadAsync(jobId, latest, ct);
    }

    public Task<IReadOnlyList<int>> ListVersionsAsync(Guid jobId, CancellationToken ct = default)
    {
        var dir = JobDir(jobId);
        if (!Directory.Exists(dir))
            return Task.FromResult<IReadOnlyList<int>>(Array.Empty<int>());

        var versions = EnumerateVersions(dir).OrderBy(v => v).ToArray();
        return Task.FromResult<IReadOnlyList<int>>(versions);
    }

    // ── Hash ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Canonical SHA256 over the WorldState with ContentHash cleared.
    /// Stable as long as CanonicalJson options don't change.
    /// </summary>
    public static string ComputeContentHash(WorldState state)
    {
        var forHash = state with { ContentHash = string.Empty };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(forHash, CanonicalJson);
        var digest = SHA256.HashData(bytes);
        return "sha256:" + Convert.ToHexString(digest).ToLowerInvariant();
    }

    // ── Paths ───────────────────────────────────────────────────────────────

    private string JobsRoot() => Path.Combine(_root, "worldstate");
    private string JobDir(Guid jobId) => Path.Combine(JobsRoot(), jobId.ToString("N"));
    private string VersionPath(Guid jobId, int version) =>
        Path.Combine(JobDir(jobId), $"{version:D6}.json");

    private static IEnumerable<int> EnumerateVersions(string dir)
    {
        foreach (var f in Directory.EnumerateFiles(dir, "*.json"))
        {
            var name = Path.GetFileNameWithoutExtension(f);
            if (int.TryParse(name, out var v)) yield return v;
        }
    }
}
