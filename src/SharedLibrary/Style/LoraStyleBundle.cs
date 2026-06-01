// Cinema OS A.2 (KAN-5) — LoRA style bundle metadata.
// A LoRA bundle pairs an Indian-art-style LoRA (.safetensors) with the metadata
// the renderer needs: trigger keywords, recommended weight, palette swatch,
// sample images, license, and the source URL the download script pulls from.
//
// The file path is RELATIVE to LoraStyleOptions.Root (default
// `C:\BharatPipeline\models\loras`). Availability is computed at runtime by
// checking whether the .safetensors actually exists on disk — Phase X is
// honest about whether a style is usable right now.

namespace SharedLibrary.Style;

public sealed record LoraStyleBundle(
    string Id,
    string DisplayName,
    string ArtTradition,                     // "Ravi Varma", "Pattachitra", "Madhubani", "Anime Myth"
    string FileName,                         // e.g. "ravi_varma.safetensors"
    IReadOnlyList<string> TriggerKeywords,   // e.g. ["ravi varma", "oil painting", "dramatic light"]
    double RecommendedWeight,                // typical SDXL LoRA weight, e.g. 0.8
    IReadOnlyList<string> PaletteHex,        // dominant colors "#RRGGBB"
    IReadOnlyList<string> SampleImageUrls,   // public references, optional
    string PromptSuffix,                     // appended to render prompts
    string NegativePrompt,                   // appended to negative prompts
    string SourceUrl,                        // HuggingFace / Civitai page
    string DownloadUrl,                      // direct .safetensors URL (resolved via download script)
    string License,                          // "CC-BY-4.0", "CreativeML Open RAIL-M", etc.
    string LicenseNotes,                     // commercial-use clarification
    string BasePresetId);                    // links to existing StyleProfilePreset for prompt fallback

public sealed class LoraStyleOptions
{
    /// <summary>Filesystem root that holds the .safetensors files + manifest.json.</summary>
    public string Root { get; set; } = @"C:\BharatPipeline\models\loras";
}

/// <summary>Runtime view: the bundle plus on-disk availability + resolved local path.</summary>
public sealed record LoraStyleStatus(
    LoraStyleBundle Bundle,
    string LocalPath,
    bool IsAvailable,
    long FileSizeBytes);
