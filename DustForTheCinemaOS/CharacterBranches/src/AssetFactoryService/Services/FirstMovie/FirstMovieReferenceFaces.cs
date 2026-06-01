// Cinema OS Phase X · M.1b.1 (KAN-23) — FirstMovie reference face registry.
//
// Locks the three FirstMovie character ids to canonical reference images and
// prompt descriptors. The reference PNGs live on the host under
//   ${FirstMovie:Refs:Root}/{characterId}.png
// (default `/app/media/firstmovie/refs`). When a file is present, the keyframe
// service uploads it to ComfyUI and turns on IPAdapter-FaceID FACEID PLUS V2
// conditioning so every keyframe is identity-locked to that face.
//
// Single source of truth — same characterId values used by VoiceService's
// FirstMovieSpeakerPresets so the producer pipeline is coherent end-to-end.

using System.Diagnostics.CodeAnalysis;

namespace AssetFactoryService.Services.FirstMovie;

public sealed record FirstMovieReferenceFace(
    string CharacterId,
    string ReferenceFileName,
    string PromptDescriptor,
    string? LoraFileName,
    double LoraStrength);

public sealed class FirstMovieReferenceFacesOptions
{
    /// <summary>Filesystem root (inside the AssetFactoryService container) holding
    /// the canonical reference PNGs, one per character id.</summary>
    public string Root { get; set; } = "/app/media/firstmovie/refs";
}

public static class FirstMovieReferenceFaces
{
    private static readonly Dictionary<string, FirstMovieReferenceFace> _byId =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["krishna"] = new(
                CharacterId: "krishna",
                ReferenceFileName: "krishna.png",
                PromptDescriptor: "young Lord Krishna, soft cobalt-blue skin, peacock feather " +
                                  "in dark curly hair, golden silk dhoti, gentle smile, large " +
                                  "lotus eyes, museum-quality Indian academic realism",
                // KAN-23: intended Indian-painterly style LoRA. File is fetched
                // lazily into ${FirstMovie:Refs:Root} on first use; absence is
                // tolerated by FirstMovieKeyframeService (falls back to prompt
                // descriptor + IPAdapter-FaceID).
                LoraFileName: "indian_painterly_v1.safetensors",
                LoraStrength: 0.55),

            ["arjuna"] = new(
                CharacterId: "arjuna",
                ReferenceFileName: "arjuna.png",
                PromptDescriptor: "young warrior prince Arjuna, athletic build, cream-gold dhoti " +
                                  "with armoured chest-plate, intense focused eyes, bow on his " +
                                  "back, painterly oil portrait, classical Indian realism",
                LoraFileName: "indian_painterly_v1.safetensors",
                LoraStrength: 0.55),

            ["narrator"] = new(
                CharacterId: "narrator",
                ReferenceFileName: "narrator.png",
                PromptDescriptor: "wise mature Indian woman storyteller, kind expression, deep " +
                                  "knowing eyes, traditional cream sari with maroon border, soft " +
                                  "warm rim light, painterly portrait",
                LoraFileName: null,
                LoraStrength: 0.0)
        };

    public static IReadOnlyCollection<FirstMovieReferenceFace> All => _byId.Values;
    public static IReadOnlyCollection<string> Ids => _byId.Keys;

    public static bool TryGet(string? characterId,
        [NotNullWhen(true)] out FirstMovieReferenceFace? face)
    {
        if (string.IsNullOrWhiteSpace(characterId))
        {
            face = null;
            return false;
        }
        return _byId.TryGetValue(characterId.Trim(), out face);
    }
}
