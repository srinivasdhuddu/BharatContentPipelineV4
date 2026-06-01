// RCOS-INFRA-3 (KAN-347) — Cinema-OS-aligned asset generators.
//
// Real Cinema OS produces STORY-DRIVEN, EMOTION-AWARE, GENERATED cinema —
// not stitched stock clips. This module wires the asset factory onto the
// Cinema OS surfaces only:
//
//   • Image / Sprite (image|environment|background|prop|sprite|character)
//        → ComfyUI workflow. Probes IComfyUiClient.IsHealthyAsync.
//          Generic text2img-from-FactoryRequest workflow is a follow-up
//          epic — declared honestly via reason "generic_text2img_not_wired".
//
//   • Video / Clip (video|clip)
//        → IBlenderJobService.SubmitAsync — the L8/L8.5 cinematic render
//          path (Geometry Nodes + EEVEE Next). The shipping default is
//          NotWiredBlenderJobService which throws NotSupportedException;
//          we translate that to honest-failure with reason "not_wired".
//
//   • Voice (voice)
//        → ICinemaVoiceProvider — Cinema OS contract over Sarvam Bulbul.
//          Default registration NotWiredCinemaVoiceProvider throws until
//          the AssetFactoryService → VoiceService bridge lands.
//
//   • Music / SFX (audio|sfx)
//        → Cinema-grade emotion-driven scoring. Not built yet — declared
//          honestly via reason "cinema_score_not_wired". The Pixabay
//          path that previously lived here was REMOVED: real Cinema OS
//          does not stitch stock music.
//
// All failures surface as AssetProviderUnavailableException; AssetFactory
// catches, signs cinema.asset.provider.unavailable.v1, and fails the job.
// There is NO fake-success path. No "stub" provider mode. No AllowStubs.

using System.Security.Cryptography;
using AssetFactoryService.Services.ComfyUI;
using Microsoft.Extensions.Logging;
using SharedLibrary.Cinematic;
using SharedLibrary.Enums;
using SharedLibrary.RenderEngines.Blender;

namespace AssetFactoryService.Services.Generators;

/// <summary>
/// Raw generator output before the factory pipeline validates / style-matches it.
/// Payload is opaque bytes; <see cref="ContentHash"/> is SHA256 hex of those bytes.
/// </summary>
public sealed record GeneratorOutput(
    string MediaType,
    byte[] Payload,
    string ContentHash,
    long SeedUsed);

public interface IAssetGenerator
{
    /// <summary>Categories this generator handles (case-insensitive match).</summary>
    IReadOnlyCollection<string> Categories { get; }
    Task<GeneratorOutput> GenerateAsync(FactoryRequest req, string promptSuffix, long seed, CancellationToken ct);
}

public interface IAssetGeneratorResolver
{
    IAssetGenerator Resolve(string category);
}

/// <summary>Last-write-wins resolver over registered <see cref="IAssetGenerator"/>s.</summary>
public sealed class AssetGeneratorResolver : IAssetGeneratorResolver
{
    private readonly Dictionary<string, IAssetGenerator> _table = new(StringComparer.OrdinalIgnoreCase);

    public AssetGeneratorResolver(IEnumerable<IAssetGenerator> generators)
    {
        foreach (var g in generators)
            foreach (var c in g.Categories)
                _table[c] = g;
    }

    public IAssetGenerator Resolve(string category)
        => _table.TryGetValue(category, out var g)
            ? g
            : throw new InvalidOperationException($"No generator registered for category '{category}'.");
}

/// <summary>
/// Deterministic bytes used by [Obsolete] legacy stub shims only. Kept so
/// pre-INFRA-3 tests still compile during the build-phase rule. NEVER used
/// in production DI — production generators throw honest failures.
/// </summary>
internal static class StubBytes
{
    public static (byte[] payload, string hash) Make(string kind, FactoryRequest req, string promptSuffix, long seed)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(kind).Append('\n')
          .Append(req.Category).Append('\n')
          .Append(req.Name).Append('\n')
          .Append(req.Nativity ?? "-").Append('\n')
          .Append(req.Behavior ?? "-").Append('\n')
          .Append(string.Join(',', req.Tags)).Append('\n')
          .Append(req.Style?.Id ?? "-").Append('\n')
          .Append(promptSuffix).Append('\n')
          .Append(seed);
        var payload = System.Text.Encoding.UTF8.GetBytes(sb.ToString());
        var hash = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();
        return (payload, hash);
    }
}

// ── Image / Sprite (ComfyUI) ────────────────────────────────────────────────

public sealed class ImageAssetGenerator : IAssetGenerator
{
    private const string Ns = "asset.factory.gen.image";
    public IReadOnlyCollection<string> Categories { get; } =
        new[] { "image", "environment", "background", "prop" };

    private readonly IComfyUiClient _comfy;
    private readonly ILogger<ImageAssetGenerator>? _log;

    public ImageAssetGenerator(IComfyUiClient comfy, ILogger<ImageAssetGenerator>? log = null)
    {
        _comfy = comfy; _log = log;
    }

    public async Task<GeneratorOutput> GenerateAsync(FactoryRequest req, string promptSuffix, long seed, CancellationToken ct)
    {
        bool healthy;
        try { healthy = await _comfy.IsHealthyAsync(ct).ConfigureAwait(false); }
        catch (Exception ex)
        {
            throw new AssetProviderUnavailableException(
                req.Category, "comfyui", "unreachable",
                $"{Ns}.comfyui.health-probe-threw: {ex.Message}");
        }
        if (!healthy)
            throw new AssetProviderUnavailableException(
                req.Category, "comfyui", "unreachable",
                $"{Ns}.comfyui.health=false");

        _ = promptSuffix; _ = seed;
        throw new AssetProviderUnavailableException(
            req.Category, "comfyui", "generic_text2img_not_wired",
            $"{Ns}.comfyui.generic-text2img-not-wired-yet");
    }
}

public sealed class SpriteAssetGenerator : IAssetGenerator
{
    private const string Ns = "asset.factory.gen.sprite";
    public IReadOnlyCollection<string> Categories { get; } = new[] { "sprite", "character" };

    private readonly IComfyUiClient _comfy;
    private readonly ILogger<SpriteAssetGenerator>? _log;

    public SpriteAssetGenerator(IComfyUiClient comfy, ILogger<SpriteAssetGenerator>? log = null)
    {
        _comfy = comfy; _log = log;
    }

    public async Task<GeneratorOutput> GenerateAsync(FactoryRequest req, string promptSuffix, long seed, CancellationToken ct)
    {
        bool healthy;
        try { healthy = await _comfy.IsHealthyAsync(ct).ConfigureAwait(false); }
        catch (Exception ex)
        {
            throw new AssetProviderUnavailableException(
                req.Category, "comfyui", "unreachable",
                $"{Ns}.comfyui.health-probe-threw: {ex.Message}");
        }
        if (!healthy)
            throw new AssetProviderUnavailableException(
                req.Category, "comfyui", "unreachable",
                $"{Ns}.comfyui.health=false");

        _ = promptSuffix; _ = seed;
        throw new AssetProviderUnavailableException(
            req.Category, "comfyui", "generic_text2img_not_wired",
            $"{Ns}.comfyui.generic-text2img-not-wired-yet");
    }
}

// ── Video / Clip (BlenderWorker — L8/L8.5 cinematic render) ─────────────────

public sealed class VideoAssetGenerator : IAssetGenerator
{
    private const string Ns = "asset.factory.gen.video";
    public IReadOnlyCollection<string> Categories { get; } = new[] { "video", "clip" };

    private readonly IBlenderJobService _blender;
    private readonly ILogger<VideoAssetGenerator>? _log;

    public VideoAssetGenerator(IBlenderJobService blender, ILogger<VideoAssetGenerator>? log = null)
    {
        _blender = blender; _log = log;
    }

    public async Task<GeneratorOutput> GenerateAsync(FactoryRequest req, string promptSuffix, long seed, CancellationToken ct)
    {
        _ = promptSuffix;

        var archetype  = ResolveArchetype(req);
        var environment = ResolveEnvironment(req);
        var camera     = BlenderCameraPresets.ShoulderTrack;

        var spec = new BlenderJobSpec(
            JobId:               Guid.NewGuid(),
            SceneNumber:         null,
            Mode:                RenderMode.BlenderAutoDirected,
            Archetype:           archetype,
            Environment:         environment,
            CameraPreset:        camera,
            RenderIrPath:        string.Empty,
            OutputMp4Path:       string.Empty,
            ProceduralIntensity: 0.8f,
            CostCeilingUsd:      0.25m);

        BlenderJobCompleted result;
        try
        {
            result = await _blender.SubmitAsync(spec, ct).ConfigureAwait(false);
        }
        catch (NotSupportedException nse)
        {
            throw new AssetProviderUnavailableException(
                req.Category, "blender", "not_wired",
                $"{Ns}.blender.not-wired: {nse.Message}");
        }
        catch (Exception ex)
        {
            throw new AssetProviderUnavailableException(
                req.Category, "blender", "submit_failed",
                $"{Ns}.blender.submit-failed: {ex.Message}");
        }

        if (!result.Succeeded)
            throw new AssetProviderUnavailableException(
                req.Category, "blender", "render_failed",
                $"{Ns}.blender.render-failed: {result.ErrorMessage ?? "(no message)"}");

        if (string.IsNullOrWhiteSpace(result.OutputMp4Path) || !File.Exists(result.OutputMp4Path))
            throw new AssetProviderUnavailableException(
                req.Category, "blender", "no_output",
                $"{Ns}.blender.no-output-mp4: path='{result.OutputMp4Path}'");

        byte[] bytes;
        try { bytes = await File.ReadAllBytesAsync(result.OutputMp4Path, ct).ConfigureAwait(false); }
        catch (Exception ex)
        {
            throw new AssetProviderUnavailableException(
                req.Category, "blender", "read_failed",
                $"{Ns}.blender.read-failed: {ex.Message}");
        }
        if (bytes.Length == 0)
            throw new AssetProviderUnavailableException(
                req.Category, "blender", "empty_payload",
                $"{Ns}.blender.empty-payload");

        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        return new GeneratorOutput("video/mp4", bytes, hash, seed);
    }

    private static string ResolveArchetype(FactoryRequest req)
    {
        var key = (req.Behavior ?? req.Name ?? "").ToLowerInvariant();
        // P-CLEAN S9: pilot character literals removed;
        // archetype resolution now keys on generic role tokens only.
        // N18 Phase U `ICharacterRoster.Get(...).RigArchetypeId` will
        // return the archetype directly from the signed registry.
        if (key.Contains("warrior"))
            return BlenderArchetypes.DivineWarrior;
        if (key.Contains("sage") || key.Contains("teach") || key.Contains("guru"))
            return BlenderArchetypes.Sage;
        if (key.Contains("worship") || key.Contains("devotee") || key.Contains("bhakti"))
            return BlenderArchetypes.Devotee;
        return BlenderArchetypes.CommonPerson;
    }

    private static string ResolveEnvironment(FactoryRequest req)
    {
        var bag = string.Join(' ', req.Tags ?? Array.Empty<string>()).ToLowerInvariant();
        bag += ' ' + (req.Nativity ?? "");
        // P-CLEAN S9: pilot location literal removed; generic
        // role token only. N18 Phase U `EnvironmentRegistry` will return
        // the environment archetype directly from a signed lookup.
        if (bag.Contains("battle")) return BlenderEnvironments.Battlefield;
        if (bag.Contains("forest") || bag.Contains("ashram")) return BlenderEnvironments.Forest;
        if (bag.Contains("palace") || bag.Contains("court")) return BlenderEnvironments.Palace;
        return BlenderEnvironments.Studio;
    }
}

// ── Voice (Cinema OS → Sarvam Bulbul via ICinemaVoiceProvider) ──────────────

public sealed class AudioAssetGenerator : IAssetGenerator
{
    private const string Ns = "asset.factory.gen.audio";
    public IReadOnlyCollection<string> Categories { get; } = new[] { "voice", "audio", "sfx" };

    private readonly ICinemaVoiceProvider _voice;
    private readonly ILogger<AudioAssetGenerator>? _log;

    public AudioAssetGenerator(ICinemaVoiceProvider voice, ILogger<AudioAssetGenerator>? log = null)
    {
        _voice = voice; _log = log;
    }

    public async Task<GeneratorOutput> GenerateAsync(FactoryRequest req, string promptSuffix, long seed, CancellationToken ct)
    {
        var category = (req.Category ?? "").ToLowerInvariant();

        // Music + SFX: Cinema OS scoring is its own epic. Stock libraries
        // are explicitly REJECTED per the Cinema OS charter.
        if (category is "audio" or "sfx")
            throw new AssetProviderUnavailableException(
                req.Category, "cinema-score", "cinema_score_not_wired",
                $"{Ns}.cinema-score.not-wired: emotion-driven scoring is a follow-up epic; stock libraries are not used in Cinema OS.");

        var voiceReq = new CinemaVoiceRequest(
            PlanItemId:    req.PlanItemId,
            CharacterName: req.Name,
            Nativity:      req.Nativity,
            Behavior:      req.Behavior,
            LanguageBcp47: ResolveLanguage(req),
            Text:          string.IsNullOrWhiteSpace(promptSuffix) ? req.Name : promptSuffix,
            EmotionTag:    ResolveEmotion(req),
            Seed:          seed);

        CinemaVoiceResult result;
        try
        {
            result = await _voice.SynthesiseAsync(voiceReq, ct).ConfigureAwait(false);
        }
        catch (NotSupportedException nse)
        {
            throw new AssetProviderUnavailableException(
                req.Category, "cinema-voice", "not_wired",
                $"{Ns}.cinema-voice.not-wired: {nse.Message}");
        }
        catch (Exception ex)
        {
            throw new AssetProviderUnavailableException(
                req.Category, "cinema-voice", "synthesise_failed",
                $"{Ns}.cinema-voice.synthesise-failed: {ex.Message}");
        }

        if (result.Payload is null || result.Payload.Length == 0)
            throw new AssetProviderUnavailableException(
                req.Category, "cinema-voice", "empty_payload",
                $"{Ns}.cinema-voice.empty-payload");

        var hash = Convert.ToHexString(SHA256.HashData(result.Payload)).ToLowerInvariant();
        var mediaType = string.IsNullOrWhiteSpace(result.MediaType) ? "audio/mpeg" : result.MediaType;
        return new GeneratorOutput(mediaType, result.Payload, hash, seed);
    }

    private static string ResolveLanguage(FactoryRequest req)
    {
        var n = (req.Nativity ?? "").ToLowerInvariant();
        if (n.Contains("hindi"))   return "hi-IN";
        if (n.Contains("tamil"))   return "ta-IN";
        if (n.Contains("telugu"))  return "te-IN";
        if (n.Contains("bengali")) return "bn-IN";
        if (n.Contains("marathi")) return "mr-IN";
        return "en-IN";
    }

    private static string ResolveEmotion(FactoryRequest req)
    {
        var b = (req.Behavior ?? "").ToLowerInvariant();
        if (b.Contains("calm") || b.Contains("teach")) return "calm";
        if (b.Contains("fierce") || b.Contains("battle")) return "fierce";
        if (b.Contains("grief") || b.Contains("lament")) return "lament";
        return "neutral";
    }
}
