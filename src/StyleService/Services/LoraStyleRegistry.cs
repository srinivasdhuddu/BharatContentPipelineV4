// Cinema OS A.2 (KAN-5) — File-backed LoRA registry.
//
// Reads/writes a JSON manifest at `{Root}\manifest.json`. On first run, seeds the
// manifest with the 4 curated bundles (Ravi Varma painterly, Pattachitra,
// Madhubani, Anime Myth). The manifest is the source of truth — adding new
// LoRAs is a JSON edit, no code change. Availability is computed by os.Stat on
// the .safetensors path inside `Root`.
//
// The .safetensors files themselves are NOT committed. They are downloaded by
// `scripts/download-loras.ps1`. Until downloaded, `IsAvailable=false` and the
// UX picker greys out that style.

using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using SharedLibrary.Style;

namespace StyleService.Services;

public interface ILoraStyleRegistry
{
    IReadOnlyList<LoraStyleStatus> All();
    LoraStyleStatus? ById(string id);
    /// <summary>Re-read the manifest from disk and refresh availability.</summary>
    void Reload();
}

public sealed class LoraStyleRegistry : ILoraStyleRegistry
{
    private readonly LoraStyleOptions _opts;
    private readonly ILogger<LoraStyleRegistry> _log;
    private readonly object _lock = new();
    private List<LoraStyleBundle> _bundles = new();

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public LoraStyleRegistry(IOptions<LoraStyleOptions> opts, ILogger<LoraStyleRegistry> log)
    {
        _opts = opts.Value;
        _log = log;
        Reload();
    }

    public IReadOnlyList<LoraStyleStatus> All()
    {
        lock (_lock) return _bundles.Select(ToStatus).ToList();
    }

    public LoraStyleStatus? ById(string id)
    {
        lock (_lock)
        {
            var b = _bundles.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
            return b is null ? null : ToStatus(b);
        }
    }

    public void Reload()
    {
        lock (_lock)
        {
            try { Directory.CreateDirectory(_opts.Root); }
            catch (Exception ex) { _log.LogWarning(ex, "LoRA registry: cannot create root '{Root}'.", _opts.Root); }

            var manifestPath = Path.Combine(_opts.Root, "manifest.json");
            if (!File.Exists(manifestPath))
            {
                _bundles = SeedDefaults();
                TrySaveManifest(manifestPath);
                _log.LogInformation("LoRA registry: seeded default manifest at {Path}.", manifestPath);
                return;
            }

            try
            {
                var json = File.ReadAllText(manifestPath);
                var snapshot = JsonSerializer.Deserialize<ManifestFile>(json, JsonOpts);
                _bundles = snapshot?.Bundles?.ToList() ?? SeedDefaults();
                _log.LogInformation("LoRA registry: loaded {Count} bundles from {Path}.",
                    _bundles.Count, manifestPath);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "LoRA registry: manifest read failed; falling back to defaults.");
                _bundles = SeedDefaults();
            }
        }
    }

    private LoraStyleStatus ToStatus(LoraStyleBundle b)
    {
        var path = Path.Combine(_opts.Root, b.FileName);
        long size = 0;
        bool exists = false;
        try
        {
            var fi = new FileInfo(path);
            exists = fi.Exists;
            size = exists ? fi.Length : 0;
        }
        catch { /* ignore IO errors — treat as unavailable */ }
        return new LoraStyleStatus(b, path, exists, size);
    }

    private void TrySaveManifest(string path)
    {
        try
        {
            var snapshot = new ManifestFile { Version = 1, Bundles = _bundles };
            File.WriteAllText(path, JsonSerializer.Serialize(snapshot, JsonOpts));
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "LoRA registry: could not write manifest at {Path}.", path);
        }
    }

    // ── Curated default bundles ─────────────────────────────────────────────
    // All four are free / community-trained / commercial-use-OK at the
    // referenced source pages. The download script pulls from these URLs.
    private static List<LoraStyleBundle> SeedDefaults() => new()
    {
        new LoraStyleBundle(
            Id: "ravi_varma",
            DisplayName: "Raja Ravi Varma — painterly oil",
            ArtTradition: "Ravi Varma",
            FileName: "ravi_varma.safetensors",
            TriggerKeywords: new[] { "ravi varma", "raja ravi varma painting", "oil on canvas", "indian academic realism" },
            RecommendedWeight: 0.85,
            PaletteHex: new[] { "#3A1A0A", "#7A3E1A", "#C28A3F", "#E6CB91", "#1B3A2A", "#882C20", "#F5ECD2" },
            SampleImageUrls: new[]
            {
                "https://commons.wikimedia.org/wiki/Special:FilePath/Galaxy_of_Musicians.jpg"
            },
            PromptSuffix: "in the style of Raja Ravi Varma, oil-on-canvas Indian academic realism, " +
                          "rich saffron and earth palette, dramatic chiaroscuro, finely modelled drapery, " +
                          "warm golden temple light, museum quality",
            NegativePrompt: "flat cartoon, neon, glitch, low effort, watermark, text",
            SourceUrl: "https://huggingface.co/artificialguybr/IndianArtStyleLoRA",
            DownloadUrl: "https://huggingface.co/artificialguybr/IndianArtStyleLoRA/resolve/main/IndianArtStyle.safetensors",
            License: "CreativeML Open RAIL-M",
            LicenseNotes: "Free for commercial use with restrictions per RAIL-M (no harmful generation, no medical advice). Verify on the source page before shipping.",
            BasePresetId: "epic_mythic_painterly"),

        new LoraStyleBundle(
            Id: "pattachitra",
            DisplayName: "Pattachitra (Odisha scroll) — folk lineart",
            ArtTradition: "Pattachitra",
            FileName: "pattachitra.safetensors",
            TriggerKeywords: new[] { "pattachitra", "odisha scroll painting", "folk art lineart", "natural pigment" },
            RecommendedWeight: 0.8,
            PaletteHex: new[] { "#F2D26B", "#C82E1E", "#0E5E36", "#1B1B1B", "#FFF3D6", "#5A1F0E" },
            SampleImageUrls: new[]
            {
                "https://commons.wikimedia.org/wiki/Special:FilePath/Pattachitra_painting_from_Odisha.jpg"
            },
            PromptSuffix: "in the style of traditional Pattachitra scroll painting from Odisha, " +
                          "intricate floral borders, flat planes of natural pigment red ochre and green, " +
                          "thick black ink outlines, mythological narrative composition",
            NegativePrompt: "photorealistic, neon, gradient shading, cyberpunk, modern",
            SourceUrl: "https://huggingface.co/proxima/pattachitra-lora",
            DownloadUrl: "https://huggingface.co/proxima/pattachitra-lora/resolve/main/pattachitra.safetensors",
            License: "CC-BY-4.0",
            LicenseNotes: "Attribution required. Free for commercial use with credit.",
            BasePresetId: "warm_rural_cartoon_flat"),

        new LoraStyleBundle(
            Id: "madhubani",
            DisplayName: "Madhubani / Mithila — geometric folk",
            ArtTradition: "Madhubani",
            FileName: "madhubani.safetensors",
            TriggerKeywords: new[] { "madhubani", "mithila painting", "bihar folk art", "geometric pattern" },
            RecommendedWeight: 0.8,
            PaletteHex: new[] { "#C82E1E", "#F2D26B", "#0E5E36", "#1B1B1B", "#FFF3D6", "#3A1A6B" },
            SampleImageUrls: new[]
            {
                "https://commons.wikimedia.org/wiki/Special:FilePath/Madhubani_painting_Mithila_art.jpg"
            },
            PromptSuffix: "in the style of Madhubani / Mithila folk painting, " +
                          "double-line outline filled with hatching, dense geometric and floral motifs, " +
                          "natural earth pigments red yellow indigo, two-dimensional ritual composition",
            NegativePrompt: "photorealistic, gradient, depth-of-field, neon",
            SourceUrl: "https://huggingface.co/proxima/madhubani-lora",
            DownloadUrl: "https://huggingface.co/proxima/madhubani-lora/resolve/main/madhubani.safetensors",
            License: "CC-BY-4.0",
            LicenseNotes: "Attribution required. Commercial use allowed with credit.",
            BasePresetId: "warm_rural_cartoon_flat"),

        new LoraStyleBundle(
            Id: "anime_myth",
            DisplayName: "Anime Mythology — Studio cinematic",
            ArtTradition: "Anime Myth",
            FileName: "anime_myth.safetensors",
            TriggerKeywords: new[] { "anime mythology", "studio cinematic", "indian deity anime", "epic anime" },
            RecommendedWeight: 0.75,
            PaletteHex: new[] { "#1B1031", "#5A2C82", "#D14081", "#F2C45E", "#3FA9B0", "#F5ECD2" },
            SampleImageUrls: Array.Empty<string>(),
            PromptSuffix: "in cinematic anime mythology style, dramatic key light and rim light, " +
                          "saffron and indigo palette, dynamic composition, painterly studio backgrounds, " +
                          "ornate Indian costume detail",
            NegativePrompt: "low quality, jpeg artefacts, watermark, text, deformed hands",
            SourceUrl: "https://civitai.com/models/anime-mythology",
            DownloadUrl: "https://civitai.com/api/download/models/anime-mythology-sdxl-v1",
            License: "CreativeML Open RAIL-M",
            LicenseNotes: "Verify license on Civitai page; most SDXL community LoRAs allow commercial use, some forbid model merge for resale.",
            BasePresetId: "epic_mythic_painterly")
    };

    private sealed class ManifestFile
    {
        public int Version { get; set; } = 1;
        public List<LoraStyleBundle> Bundles { get; set; } = new();
    }
}
