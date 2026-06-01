using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Intelligence.Bgm.V1;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;

namespace BgmService.Controllers;

/// <summary>
/// Local BGM track selector. Returns a track path from the mounted BGM library
/// at <c>/app/bgm-library</c> (DEPLOY.3 bind mount). Used by OrchestratorService
/// to wire background music into cinematic renders.
///
/// File naming convention varies — current library uses
/// <c>{n}_{kind} - Track {n} ({hash}).mp3</c>. We accept any .mp3 in the library
/// and let callers filter by name pattern when desired.
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/[controller]")]
public class BgmSelectController : ControllerBase
{
    private readonly ILogger<BgmSelectController> _logger;
    private readonly string _libraryPath;

    public BgmSelectController(IConfiguration cfg, ILogger<BgmSelectController> logger)
    {
        _logger = logger;
        _libraryPath = cfg["MediaStorage:BgmLibraryPath"]
            ?? Environment.GetEnvironmentVariable("MediaStorage__BgmLibraryPath")
            ?? "/app/bgm-library";
    }

    /// <summary>
    /// Pick a BGM track for the given niche/mood/duration. Returns the absolute
    /// file path inside the container's view of the mounted library so consumers
    /// (e.g. CinematicRenderService) sharing the same bind mount can read it.
    /// </summary>
    /// <param name="niche">Optional niche hint (e.g. <c>IndianCulture</c>) — best-effort filename match.</param>
    /// <param name="mood">Optional mood hint (e.g. <c>Devotional</c>) — best-effort filename match.</param>
    /// <param name="durationSec">Target render duration; advisory only, not used for trimming.</param>
    [HttpGet("track")]
    [ProducesResponseType(typeof(BgmSelectResponse), 200)]
    [ProducesResponseType(404)]
    public IActionResult Select(
        [FromQuery] string? niche = null,
        [FromQuery] string? mood = null,
        [FromQuery] double? durationSec = null)
    {
        if (!Directory.Exists(_libraryPath))
        {
            _logger.LogWarning("BGM library not found at {Path}", _libraryPath);
            return NotFound(new { error = $"BGM library directory does not exist: {_libraryPath}" });
        }

        var allTracks = Directory.GetFiles(_libraryPath, "*.mp3", SearchOption.TopDirectoryOnly);
        if (allTracks.Length == 0)
        {
            _logger.LogWarning("BGM library at {Path} contains no .mp3 files", _libraryPath);
            return NotFound(new { error = "BGM library is empty." });
        }

        // Best-effort filter: prefer files whose names contain the niche/mood
        // substring (case-insensitive). Falls back to the full set if no matches.
        IEnumerable<string> candidates = allTracks;
        if (!string.IsNullOrWhiteSpace(niche))
        {
            var n = niche.ToLowerInvariant();
            var filtered = allTracks.Where(p => Path.GetFileName(p).ToLowerInvariant().Contains(n)).ToArray();
            if (filtered.Length > 0) candidates = filtered;
        }
        if (!string.IsNullOrWhiteSpace(mood))
        {
            var m = mood.ToLowerInvariant();
            var filtered = candidates.Where(p => Path.GetFileName(p).ToLowerInvariant().Contains(m)).ToArray();
            if (filtered.Length > 0) candidates = filtered;
        }

        var pool = candidates as string[] ?? candidates.ToArray();
        // Phase V (Census V2 commit 213931a): deterministic selection.
        // Same (niche, mood, durationSec, pool fingerprint) tuple always
        // picks the same track. Replayable across container restarts and
        // different host filesystems (sort is OrdinalIgnoreCase inside Pick).
        var seedKey = DeterministicBgmPicker.SeedKey(
            niche, mood, (durationSec?.ToString("R", System.Globalization.CultureInfo.InvariantCulture)),
            string.Join(";", pool.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).Select(Path.GetFileName)));
        var picked   = DeterministicBgmPicker.Pick(pool, seedKey);
        var fileName = Path.GetFileName(picked);

        _logger.LogInformation(
            "BGM selected: {File} (niche={Niche}, mood={Mood}, durationSec={Dur}, poolSize={PoolSize})",
            fileName, niche, mood, durationSec, pool.Length);

        return Ok(new BgmSelectResponse(
            TrackPath: picked,
            FileName:  fileName,
            PoolSize:  pool.Length,
            LibraryPath: _libraryPath));
    }
}

/// <summary>
/// Response DTO for <c>GET /api/bgmselect/track</c>.
/// </summary>
/// <param name="TrackPath">Absolute path inside the BgmService container; same path is reachable from any container that bind-mounts the library at the same target.</param>
/// <param name="FileName">Bare filename for logs/UI.</param>
/// <param name="PoolSize">Number of tracks the selector chose from after niche/mood filtering.</param>
/// <param name="LibraryPath">The library root used by the selector (for diagnostics).</param>
public record BgmSelectResponse(string TrackPath, string FileName, int PoolSize, string LibraryPath);
