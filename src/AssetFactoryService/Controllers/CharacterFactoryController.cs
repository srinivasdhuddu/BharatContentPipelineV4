// Cinema OS A.3 (KAN-10) — Character factory controller.
//
// REST surface called out in KAN-10:
//   POST /api/character/generate { prompt, characterRef, seed }
// We implement this explicitly so callers can drive multi-angle reference
// generation deterministically (same character + 8 different seeds = 8 angles
// of identical face).

using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using AssetFactoryService.Services;
using AssetFactoryService.Services.ComfyUI;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Models;

namespace AssetFactoryService.Controllers;

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/character")]
public sealed class CharacterFactoryController : ControllerBase
{
    private readonly ICharacterImageService _service;
    private readonly ILogger<CharacterFactoryController> _log;

    public CharacterFactoryController(ICharacterImageService service, ILogger<CharacterFactoryController> log)
    {
        _service = service;
        _log = log;
    }

    /// <summary>
    /// Body shape:
    /// {
    ///   "characterId": "hero",
    ///   "name": "Hero",
    ///   "physicalDescription": "youthful protagonist...",
    ///   "clothing": "yellow silk dhoti, feather crown",
    ///   "distinctiveFeatures": "lotus eyes, gentle smile",
    ///   "visualArtStyle": "raja ravi varma painterly oil",
    ///   "loraFileName": "ravi_varma.safetensors",
    ///   "referenceImagePath": "C:/.../hero_seed.png",   // optional, drives IPAdapter-FaceID
    ///   "seed": 42,
    ///   "extraPositivePrompt": "three-quarter angle"        // optional, e.g. for multi-angle generation
    /// }
    /// </summary>
    [HttpPost("generate")]
    public async Task<IActionResult> Generate([FromBody] CharacterGenerateRequest body, CancellationToken ct)
    {
        if (body is null) return BadRequest(new { error = "Body required." });
        if (string.IsNullOrWhiteSpace(body.Name) && string.IsNullOrWhiteSpace(body.PhysicalDescription))
            return BadRequest(new { error = "Either name or physicalDescription is required." });

        var character = new Character
        {
            CharacterId = string.IsNullOrWhiteSpace(body.CharacterId) ? Guid.NewGuid().ToString() : body.CharacterId!,
            Name = body.Name ?? "Unnamed",
            PhysicalDescription = body.PhysicalDescription ?? "",
            Clothing = body.Clothing ?? "",
            DistinctiveFeatures = body.DistinctiveFeatures ?? "",
            ArtStyleNotes = body.VisualArtStyle ?? "",
            LocalFilePath = body.ReferenceImagePath,
            ReferenceImagePath = body.ReferenceImagePath
        };

        var rq = new CharacterReferenceRequest
        {
            Character = character,
            VisualArtStyle = body.VisualArtStyle ?? "",
            Niche = body.Niche,
            ScriptId = body.ScriptId == Guid.Empty ? Guid.NewGuid() : body.ScriptId
        };

        try
        {
            // We need explicit seed + lora control: prefer ComfyUiCharacterImageService when wired.
            if (_service is ComfyUiCharacterImageService comfy)
            {
                var result = await comfy.GenerateAsync(rq,
                    seed: body.Seed,
                    ct: ct,
                    loraFileName: body.LoraFileName,
                    extraPositivePrompt: body.ExtraPositivePrompt).ConfigureAwait(false);
                return Ok(result);
            }
            // Fallback: default contract, no seed/lora steering (gpt-image path).
            var fallback = await _service.GenerateCharacterPortraitAsync(rq).ConfigureAwait(false);
            return Ok(fallback);
        }
        catch (InvalidOperationException ex)
        {
            _log.LogWarning(ex, "Character generation failed for {Name}", body.Name);
            return StatusCode(502, new { error = ex.Message });
        }
        catch (TimeoutException ex)
        {
            _log.LogError(ex, "ComfyUI timeout for {Name}", body.Name);
            return StatusCode(504, new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Unexpected character-generate error.");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    public sealed class CharacterGenerateRequest
    {
        public string? CharacterId { get; set; }
        public string? Name { get; set; }
        public string? PhysicalDescription { get; set; }
        public string? Clothing { get; set; }
        public string? DistinctiveFeatures { get; set; }
        public string? VisualArtStyle { get; set; }
        public string? LoraFileName { get; set; }
        public string? ReferenceImagePath { get; set; }
        public string? ExtraPositivePrompt { get; set; }
        public long Seed { get; set; }
        public Guid ScriptId { get; set; }
        public ContentNiche Niche { get; set; }
    }
}
