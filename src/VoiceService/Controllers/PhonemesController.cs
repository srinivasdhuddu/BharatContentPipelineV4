using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Models;
using SharedLibrary.Narrative.Audio;

namespace VoiceService.Controllers;

/// <summary>
/// BNOS Layer 8 — phoneme alignment endpoint.
///
/// <para>
/// Wire shape per <c>BHARAT_NARRATIVE_OS_MASTER §G</c>:
/// <c>POST /api/phonemes</c> → <c>[{ p, t, d }, ...]</c>.
/// </para>
/// <para>
/// Today this is a deterministic stand-in (<see cref="DeterministicPhonemeGenerator"/>) so
/// upstream services can integrate against a stable contract before the real
/// ASR-based aligner is wired in.
/// </para>
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/[controller]")]
public sealed class PhonemesController : ControllerBase
{
    private readonly IDeterministicPhonemeGenerator _generator;
    private readonly ILogger<PhonemesController> _logger;

    public PhonemesController(IDeterministicPhonemeGenerator generator, ILogger<PhonemesController> logger)
    {
        _generator = generator;
        _logger = logger;
    }

    /// <summary>Compute phoneme alignment for the given text.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<Phoneme>>), 200)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<Phoneme>>), 400)]
    public IActionResult Align([FromBody] PhonemeAlignmentRequest request)
    {
        if (request is null)
        {
            return BadRequest(ApiResponse<IReadOnlyList<Phoneme>>.Fail("Request body is required."));
        }
        if (string.IsNullOrEmpty(request.Text))
        {
            return BadRequest(ApiResponse<IReadOnlyList<Phoneme>>.Fail("Text is required."));
        }
        if (!(request.DurationSeconds > 0.0))
        {
            return BadRequest(ApiResponse<IReadOnlyList<Phoneme>>.Fail("DurationSeconds must be > 0."));
        }

        try
        {
            var lang = string.IsNullOrWhiteSpace(request.Language) ? "en-IN" : request.Language;
            var phonemes = _generator.Generate(request.Text, request.DurationSeconds, lang);
            _logger.LogInformation("Phonemes aligned. Chars={Chars} Phonemes={Count} Duration={Duration}s Lang={Lang}",
                request.Text.Length, phonemes.Count, request.DurationSeconds, lang);
            return Ok(ApiResponse<IReadOnlyList<Phoneme>>.Ok(phonemes));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Phoneme alignment failed.");
            return StatusCode(500, ApiResponse<IReadOnlyList<Phoneme>>.Fail(ex.Message));
        }
    }
}

/// <summary>
/// Request body for <c>POST /api/phonemes</c>.
/// </summary>
public sealed class PhonemeAlignmentRequest
{
    /// <summary>Text to align (required).</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Target audio duration in seconds (required, &gt; 0).</summary>
    public double DurationSeconds { get; set; }

    /// <summary>BCP-47-ish language tag. Defaults to <c>"en-IN"</c> when empty.</summary>
    public string? Language { get; set; }
}
