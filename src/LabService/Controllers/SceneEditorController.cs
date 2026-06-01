using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using LabService.Models;
using LabService.Services;
using Microsoft.AspNetCore.Mvc;

namespace LabService.Controllers;

/// <summary>
/// M3 — Video Edit Lab. Scene-level editor that lets the creator mutate any
/// scene (narration, image, BGM, timing) without re-running the whole pipeline.
/// Edits are append-only in <c>lab.SceneEdits</c>; re-render is a first-class
/// operation that hands off to CinematicRenderService.
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/lab/editor")]
public class SceneEditorController : ControllerBase
{
    private readonly ISceneEditorService _editor;
    private readonly ILabHttpDispatcher _dispatcher;
    private readonly ILogger<SceneEditorController> _logger;

    public SceneEditorController(
        ISceneEditorService editor,
        ILabHttpDispatcher dispatcher,
        ILogger<SceneEditorController> logger)
    {
        _editor = editor;
        _dispatcher = dispatcher;
        _logger = logger;
    }

    /// <summary>Fetch all scenes (with any edits layered in) for a job+language.</summary>
    [HttpGet("jobs/{jobId:guid}/variants/{language}/scenes")]
    public async Task<ActionResult<SceneListResponse>> GetScenes(
        Guid jobId, string language, CancellationToken ct)
    {
        var result = await _editor.GetScenesAsync(jobId, language, ct);
        if (result == null) return NotFound($"No language job found for JobId={jobId}, Language={language}.");
        return Ok(result);
    }

    /// <summary>Append an edit to the scene (new version). Idempotent, never destructive.</summary>
    [HttpPut("jobs/{jobId:guid}/variants/{language}/scenes/{sceneNumber:int}")]
    public async Task<ActionResult<SceneEditEntity>> UpdateScene(
        Guid jobId, string language, int sceneNumber,
        [FromBody] UpdateSceneRequest req, CancellationToken ct)
    {
        var row = await _editor.UpdateSceneAsync(jobId, language, sceneNumber, req, ct);
        return Ok(row);
    }

    /// <summary>Regenerate just one scene's image via AssetFactoryService. Saves a new edit row.</summary>
    [HttpPost("jobs/{jobId:guid}/variants/{language}/scenes/{sceneNumber:int}/regenerate-image")]
    public async Task<ActionResult<SceneEditEntity>> RegenerateImage(
        Guid jobId, string language, int sceneNumber,
        [FromBody] RegenerateSceneImageRequest req, CancellationToken ct)
    {
        var desc = string.IsNullOrWhiteSpace(req.VisualDescription)
            ? $"Cinematic scene #{sceneNumber} for {language}"
            : req.VisualDescription!;
        var style = string.IsNullOrWhiteSpace(req.VisualArtStyle)
            ? "Traditional Indian painting, cinematic lighting, rich color"
            : req.VisualArtStyle!;

        var localPath = await _dispatcher.RegenerateSceneImageAsync(jobId, language, sceneNumber, desc, style, ct);
        if (string.IsNullOrWhiteSpace(localPath))
            return StatusCode(502, "AssetFactoryService did not return an image path.");

        // Convert absolute path to relative path for /api/media URL.
        // Example: /app/media/scenes/abc.png  →  scenes/abc.png
        var rel = localPath;
        var idx = rel.Replace('\\', '/').IndexOf("/media/", StringComparison.OrdinalIgnoreCase);
        if (idx >= 0) rel = rel.Replace('\\', '/').Substring(idx + "/media/".Length);

        var updated = await _editor.UpdateSceneAsync(jobId, language, sceneNumber,
            new UpdateSceneRequest(null, rel, null, null, null, null, req.EditedBy), ct);
        return Ok(updated);
    }

    /// <summary>Audit log — every edit ever made to this job+language, newest first per scene.</summary>
    [HttpGet("jobs/{jobId:guid}/variants/{language}/history")]
    public async Task<ActionResult<IReadOnlyList<SceneEditEntity>>> History(
        Guid jobId, string language, CancellationToken ct)
    {
        var rows = await _editor.GetEditHistoryAsync(jobId, language, ct);
        return Ok(rows);
    }
}
