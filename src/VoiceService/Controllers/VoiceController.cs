using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Models;
using SharedLibrary.Enums;
using VoiceService.Services;

namespace VoiceService.Controllers;

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/[controller]")]
public class VoiceController : ControllerBase
{
    private readonly IVoiceService _service;
    private readonly ILogger<VoiceController> _logger;

    public VoiceController(IVoiceService service, ILogger<VoiceController> logger)
    {
        _service = service;
        _logger  = logger;
    }

    /// <summary>Generate voice audio for a language variant.</summary>
    [HttpPost("synthesise")]
    [ProducesResponseType(typeof(ApiResponse<string>), 200)]
    public async Task<IActionResult> Synthesise([FromBody] LanguageVariant variant,
        CancellationToken ct)
    {
        try
        {
            var path = await _service.SynthesiseAsync(variant, ct);
            return Ok(ApiResponse<string>.Ok(path));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Voice synthesis failed for {Language}", variant.Language);
            return StatusCode(500, ApiResponse<string>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Generate voice audio with configurable settings.
    /// Used by the orchestrator's VoiceStageExecutor.
    /// </summary>
    [HttpPost("generate")]
    [ProducesResponseType(typeof(ApiResponse<VoiceGenerationResult>), 200)]
    public async Task<IActionResult> Generate([FromBody] VoiceGenerationRequest request, CancellationToken ct)
    {
        try
        {
            _logger.LogInformation("Voice generation request. LanguageJobId={LanguageJobId}, Language={Language}", 
                request.LanguageJobId, request.Language);

            // Parse the language enum
            if (!Enum.TryParse<Language>(request.Language, out var language))
            {
                return BadRequest(ApiResponse<VoiceGenerationResult>.Fail($"Invalid language: {request.Language}"));
            }

            if (string.IsNullOrWhiteSpace(request.NarrationText))
            {
                return BadRequest(ApiResponse<VoiceGenerationResult>.Fail("NarrationText is required"));
            }

            // Create a LanguageVariant to use the existing synthesis logic
            var variant = new LanguageVariant
            {
                JobId = request.LanguageJobId,
                Language = language,
                TranslatedNarration = request.NarrationText
            };

            var path = await _service.SynthesiseAsync(variant, ct);

            // Get file info for response
            var fileInfo = new FileInfo(path);
            var durationSeconds = GetAudioDuration(path);

            var result = new VoiceGenerationResult
            {
                AudioFilePath = path,
                AudioUrl = $"/api/voice/audio/{Path.GetFileName(path)}",
                VoiceId = request.VoiceId ?? "default",
                DurationSeconds = durationSeconds,
                CostUsd = EstimateCost(request.NarrationText.Length)
            };

            _logger.LogInformation("Voice generated. LanguageJobId={LanguageJobId}, Path={Path}, Duration={Duration}s", 
                request.LanguageJobId, path, durationSeconds);

            return Ok(ApiResponse<VoiceGenerationResult>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Voice generation failed for LanguageJobId={LanguageJobId}", request.LanguageJobId);
            return StatusCode(500, ApiResponse<VoiceGenerationResult>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Compute exact audio duration. For WAV (RIFF) files we parse the fmt and
    /// data chunks directly so the value is byte-exact (fixes Bug #8: previous
    /// implementation divided file-size by a fixed 16KB/s assuming 128kbps MP3,
    /// which inflated WAV durations by ~2.75x because real WAV is 44.1KB/s mono).
    /// MP3 / unknown formats fall back to the file-size heuristic.
    /// </summary>
    private static double GetAudioDuration(string audioPath)
    {
        try
        {
            if (string.Equals(Path.GetExtension(audioPath), ".wav", StringComparison.OrdinalIgnoreCase))
            {
                var d = TryReadWavDurationSeconds(audioPath);
                if (d > 0) return d;
            }
        }
        catch (Exception)
        {
            // Swallow and fall back — we never want duration probing to break the synth flow.
        }

        // Fallback: rough estimate for non-WAV (MP3 ~128kbps = 16KB/sec).
        var fileInfo = new FileInfo(audioPath);
        return fileInfo.Length / 16000.0;
    }

    /// <summary>
    /// Minimal RIFF/WAVE parser — reads fmt chunk (sampleRate, channels,
    /// bitsPerSample) and data chunk size, returns dataSize / byteRate seconds.
    /// Returns 0 if the file is not a recognisable PCM WAV.
    /// </summary>
    private static double TryReadWavDurationSeconds(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var br = new BinaryReader(fs);

        if (fs.Length < 44) return 0;
        if (new string(br.ReadChars(4)) != "RIFF") return 0;
        br.ReadInt32(); // RIFF size
        if (new string(br.ReadChars(4)) != "WAVE") return 0;

        int sampleRate = 0, channels = 0, bitsPerSample = 0;
        long dataSize = 0;

        while (fs.Position < fs.Length - 8)
        {
            var id = new string(br.ReadChars(4));
            var size = br.ReadUInt32();
            if (id == "fmt ")
            {
                br.ReadInt16();           // audioFormat (1=PCM, 3=IEEE float)
                channels = br.ReadInt16();
                sampleRate = br.ReadInt32();
                br.ReadInt32();           // byteRate
                br.ReadInt16();           // blockAlign
                bitsPerSample = br.ReadInt16();
                var consumed = 16;
                if (size > consumed) fs.Seek(size - consumed, SeekOrigin.Current);
            }
            else if (id == "data")
            {
                dataSize = size;
                break;
            }
            else
            {
                fs.Seek(size, SeekOrigin.Current);
            }
        }

        if (sampleRate <= 0 || channels <= 0 || bitsPerSample <= 0 || dataSize <= 0) return 0;
        var byteRate = (long)sampleRate * channels * (bitsPerSample / 8);
        return byteRate <= 0 ? 0 : (double)dataSize / byteRate;
    }

    /// <summary>
    /// Estimate cost based on ElevenLabs pricing. // LAW-6-FALLBACK-OK
    /// ~$0.30 per 1000 characters for Creator tier.
    /// </summary>
    private static decimal EstimateCost(int characterCount)
    {
        return Math.Round((decimal)characterCount / 1000m * 0.30m, 4);
    }
}

/// <summary>
/// Request model for voice generation endpoint.
/// </summary>
public class VoiceGenerationRequest
{
    public Guid LanguageJobId { get; set; }
    public string NarrationText { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public string? LanguageCode { get; set; }
    public string? VoiceId { get; set; }
    public string? Emotion { get; set; }
    public float? Speed { get; set; }
    public string? Tone { get; set; }
}

/// <summary>
/// Result from voice generation service.
/// </summary>
public class VoiceGenerationResult
{
    public string AudioFilePath { get; set; } = string.Empty;
    public string? AudioUrl { get; set; }
    public string VoiceId { get; set; } = string.Empty;
    public double? DurationSeconds { get; set; }
    public decimal? CostUsd { get; set; }
}
