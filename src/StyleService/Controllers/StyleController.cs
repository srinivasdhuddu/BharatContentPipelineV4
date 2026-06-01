using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Models.World;
using SharedLibrary.Style;
using StyleService.Models;
using StyleService.Services;

namespace StyleService.Controllers;

/// <summary>
/// V3.1 StyleService :5013 — HTTP surface.
///   POST /api/style/resolve        -> StyleProfile + reasons
///   POST /api/style/score          -> style match breakdown
///   GET  /api/style/profiles       -> all seeded presets (for UI picker)
///   GET  /api/style/profiles/{id}  -> one preset
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/style")]
public sealed class StyleController : ControllerBase
{
    private readonly IStyleProfileRegistry _registry;
    private readonly IStyleResolver        _resolver;
    private readonly IStyleMatcher         _matcher;
    private readonly ILoraStyleRegistry    _loras;

    public StyleController(
        IStyleProfileRegistry registry,
        IStyleResolver resolver,
        IStyleMatcher matcher,
        ILoraStyleRegistry loras)
    {
        _registry = registry;
        _resolver = resolver;
        _matcher  = matcher;
        _loras    = loras;
    }

    /// <summary>List Indian art-style LoRA bundles with on-disk availability.</summary>
    [HttpGet("loras")]
    public ActionResult<IEnumerable<object>> ListLoras() =>
        Ok(_loras.All().Select(s => new
        {
            id = s.Bundle.Id,
            displayName = s.Bundle.DisplayName,
            artTradition = s.Bundle.ArtTradition,
            triggerKeywords = s.Bundle.TriggerKeywords,
            recommendedWeight = s.Bundle.RecommendedWeight,
            paletteHex = s.Bundle.PaletteHex,
            sampleImageUrls = s.Bundle.SampleImageUrls,
            promptSuffix = s.Bundle.PromptSuffix,
            negativePrompt = s.Bundle.NegativePrompt,
            sourceUrl = s.Bundle.SourceUrl,
            license = s.Bundle.License,
            licenseNotes = s.Bundle.LicenseNotes,
            basePresetId = s.Bundle.BasePresetId,
            isAvailable = s.IsAvailable,
            localPath = s.LocalPath,
            fileSizeBytes = s.FileSizeBytes
        }));

    [HttpGet("loras/{id}")]
    public IActionResult GetLora(string id)
    {
        var s = _loras.ById(id);
        return s is null ? NotFound() : Ok(s);
    }

    [HttpPost("loras/reload")]
    public IActionResult ReloadLoras()
    {
        _loras.Reload();
        return Ok(new { reloaded = true, count = _loras.All().Count });
    }

    [HttpPost("resolve")]
    public ActionResult<ResolveStyleResponse> Resolve([FromBody] ResolveStyleRequest request)
    {
        if (request is null) return BadRequest("Request body required.");
        var result = _resolver.Resolve(request);
        return Ok(new ResolveStyleResponse
        {
            Profile        = result.Profile,
            ChosenPresetId = result.ChosenPresetId,
            Reasons        = result.Reasons
        });
    }

    [HttpPost("score")]
    public ActionResult<ScoreStyleResponse> Score([FromBody] ScoreStyleRequest request)
    {
        if (request is null || request.Candidate is null)
            return BadRequest("Candidate is required.");

        StyleProfilePreset? preset = null;

        if (!string.IsNullOrWhiteSpace(request.ProfileId))
        {
            preset = _registry.ById(request.ProfileId!);
            if (preset is null) return NotFound($"Profile '{request.ProfileId}' not found.");
        }
        else if (request.Profile is not null)
        {
            // Inline profile: match against the preset with the same id (uses its palette);
            // falls back to a minimal synthetic preset when the caller supplies a one-off.
            preset = _registry.ById(request.Profile.Id)
                     ?? new StyleProfilePreset(request.Profile,
                            ReferencePaletteRgb: Array.Empty<int>(),
                            SignatureTags:       Array.Empty<string>(),
                            NicheAffinity:       Array.Empty<string>(),
                            MoodAffinity:        Array.Empty<string>());
        }
        else
        {
            return BadRequest("Either profileId or profile must be supplied.");
        }

        var score = _matcher.Score(request.Candidate, preset);
        return Ok(score);
    }

    [HttpGet("profiles")]
    public ActionResult<IEnumerable<StyleProfile>> ListProfiles() =>
        Ok(_registry.All.Select(p => p.Profile));

    [HttpGet("profiles/{id}")]
    public ActionResult<StyleProfile> GetProfile(string id)
    {
        var p = _registry.ById(id);
        return p is null ? NotFound() : Ok(p.Profile);
    }
}

public sealed class ResolveStyleResponse
{
    public StyleProfile Profile          { get; set; } = default!;
    public string       ChosenPresetId   { get; set; } = string.Empty;
    public IReadOnlyList<string> Reasons { get; set; } = Array.Empty<string>();
}
