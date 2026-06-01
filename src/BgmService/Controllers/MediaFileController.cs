using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;

namespace BgmService.Controllers;

/// <summary>
/// Serves files from the shared media volume (<c>/app/media</c> in container,
/// configurable via <c>MediaStorage:BasePath</c> in dev) so the client/UI can
/// stream cinematic outputs (e.g. <c>/api/media/render/{id}.mp4</c>),
/// generated scene images (<c>/api/media/scenes/...</c>), character refs, etc.
///
/// Added as part of V3.1 M1.4 — cinematic URL serving. See CINEMATIC_TRACKER.md.
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/media")]
public class MediaFileController : ControllerBase
{
    private readonly string _basePath;
    private readonly ILogger<MediaFileController> _logger;
    private static readonly FileExtensionContentTypeProvider _ctp = new();

    public MediaFileController(IConfiguration config, ILogger<MediaFileController> logger)
    {
        _basePath = config["MediaStorage:BasePath"] ?? "/app/media";
        _logger = logger;
    }

    /// <summary>Stream a cinematic render output. Example: <c>/api/media/render/abc.mp4</c>.</summary>
    [HttpGet("render/{fileName}")]
    public IActionResult GetRender(string fileName) => StreamUnder("render", fileName);

    /// <summary>Stream a generated scene image.</summary>
    [HttpGet("scenes/{fileName}")]
    public IActionResult GetSceneImage(string fileName) => StreamUnder("scenes", fileName);

    /// <summary>Stream a mixed-audio file.</summary>
    [HttpGet("audio/{fileName}")]
    public IActionResult GetAudio(string fileName) => StreamUnder("audio", fileName);

    /// <summary>Stream a character reference image.</summary>
    [HttpGet("characters/{fileName}")]
    public IActionResult GetCharacterImage(string fileName) => StreamUnder("characters", fileName);

    /// <summary>
    /// Catch-all: stream any file under the media root via its relative path.
    /// Supports nested layouts like <c>{scriptId}/characters/abc.png</c> that
    /// MediaService generates for lab-generated assets.
    /// </summary>
    [HttpGet("file/{**relativePath}")]
    public IActionResult GetAny(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) ||
            relativePath.Contains("..", StringComparison.Ordinal) ||
            Path.IsPathRooted(relativePath))
        {
            return BadRequest("Invalid file path.");
        }

        var fullPath = Path.GetFullPath(Path.Combine(_basePath, relativePath));
        var safeRoot = Path.GetFullPath(_basePath);
        if (!fullPath.StartsWith(safeRoot, StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest("Invalid file path.");
        }
        if (!System.IO.File.Exists(fullPath))
        {
            _logger.LogWarning("Media file not found. Path={Path}", fullPath);
            return NotFound();
        }

        if (!_ctp.TryGetContentType(fullPath, out var contentType))
            contentType = "application/octet-stream";

        return PhysicalFile(fullPath, contentType, enableRangeProcessing: true);
    }

    private IActionResult StreamUnder(string subfolder, string fileName)
    {
        // Guard against path traversal.
        if (string.IsNullOrWhiteSpace(fileName) ||
            fileName.Contains("..", StringComparison.Ordinal) ||
            Path.IsPathRooted(fileName) ||
            fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return BadRequest("Invalid file name.");
        }

        var fullPath = Path.GetFullPath(Path.Combine(_basePath, subfolder, fileName));
        var safeRoot = Path.GetFullPath(Path.Combine(_basePath, subfolder));
        if (!fullPath.StartsWith(safeRoot, StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest("Invalid file path.");
        }
        if (!System.IO.File.Exists(fullPath))
        {
            _logger.LogWarning("Media file not found. Path={Path}", fullPath);
            return NotFound();
        }

        if (!_ctp.TryGetContentType(fullPath, out var contentType))
            contentType = "application/octet-stream";

        // Enable range requests so the browser's <video> tag can seek.
        return PhysicalFile(fullPath, contentType, enableRangeProcessing: true);
    }
}
