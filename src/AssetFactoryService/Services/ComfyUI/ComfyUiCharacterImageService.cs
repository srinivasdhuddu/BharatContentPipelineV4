// Cinema OS A.3 (KAN-10) — ComfyUI character image service.
//
// Honest implementation of ICharacterImageService that drives a real ComfyUI
// instance. Workflow:
//   1. Build the SDXL prompt from Character + VisualArtStyle + niche.
//   2. If the Character has a ReferenceImagePath OR LocalFilePath, upload it to
//      ComfyUI and switch on IPAdapter-FaceID conditioning so subsequent
//      portraits stay identity-locked.
//   3. POST /prompt, poll /history, download the saved PNG, save under MediaBasePath/characters/.
//
// Failure modes:
//   • ComfyUI unreachable      -> InvalidOperationException (bubble up to controller).
//   • Workflow returns no image -> InvalidOperationException with the error blob.
//   • Timeout                  -> TimeoutException.
// No silent fallback to a stub. The caller picks GptImageCharacterService when
// they want the cloud path.

using System.Text.Json;
using AssetFactoryService.Services;
using SharedLibrary.Models;
using Microsoft.Extensions.Options;

namespace AssetFactoryService.Services.ComfyUI;

public sealed class ComfyUiCharacterImageService : ICharacterImageService
{
    public const string ProviderId = "comfyui";

    private readonly IComfyUiClient _comfy;
    private readonly ComfyUiOptions _opts;
    private readonly IHttpClientFactory _httpFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<ComfyUiCharacterImageService> _log;

    public ComfyUiCharacterImageService(
        IComfyUiClient comfy,
        IOptions<ComfyUiOptions> opts,
        IHttpClientFactory httpFactory,
        IConfiguration config,
        ILogger<ComfyUiCharacterImageService> log)
    {
        _comfy = comfy;
        _opts = opts.Value;
        _httpFactory = httpFactory;
        _config = config;
        _log = log;
    }

    public async Task<CharacterReferenceResult> GenerateCharacterPortraitAsync(
        CharacterReferenceRequest request)
        => await GenerateAsync(request, seed: 0, ct: CancellationToken.None).ConfigureAwait(false);

    public async Task<Dictionary<string, CharacterReferenceResult>> GenerateAllCharacterPortraitsAsync(
        List<Character> characters, string visualArtStyle, ContentNiche niche, Guid scriptId)
    {
        var results = new Dictionary<string, CharacterReferenceResult>();
        foreach (var c in characters)
        {
            var rq = new CharacterReferenceRequest
            {
                Character = c,
                VisualArtStyle = visualArtStyle,
                Niche = niche,
                ScriptId = scriptId
            };
            results[c.CharacterId] = await GenerateAsync(rq, seed: 0, ct: CancellationToken.None)
                .ConfigureAwait(false);
        }
        return results;
    }

    /// <summary>
    /// Public for the CharacterFactoryController which needs explicit seed control
    /// (to render the same character at multiple angles deterministically).
    /// </summary>
    public async Task<CharacterReferenceResult> GenerateAsync(
        CharacterReferenceRequest request,
        long seed,
        CancellationToken ct,
        string? loraFileName = null,
        string? styleSuffix = null,
        string? extraPositivePrompt = null)
    {
        if (request.Character is null)
            throw new ArgumentException("Character is required.", nameof(request));

        if (!await _comfy.IsHealthyAsync(ct).ConfigureAwait(false))
            throw new InvalidOperationException(
                $"ComfyUI not reachable at {_opts.BaseUrl}. Start the comfyui container or set CharacterImage:Provider=gpt-image.");

        // Step 1: assemble prompt.
        var c = request.Character;
        var artStyle = request.VisualArtStyle ?? "Indian academic realism, painterly oil";
        var trail = string.IsNullOrWhiteSpace(styleSuffix)
            ? "high detail, cinematic lighting, museum quality"
            : styleSuffix;
        var positive = string.Join(", ", new[]
        {
            $"portrait of {c.Name}",
            c.PhysicalDescription,
            c.Clothing,
            c.DistinctiveFeatures,
            artStyle,
            extraPositivePrompt,
            trail
        }.Where(s => !string.IsNullOrWhiteSpace(s)));

        var negative = string.Join(", ", new[]
        {
            "deformed", "extra limbs", "mutated hands", "watermark", "text",
            "blurry", "low quality", "duplicate face", "bad anatomy"
        });

        // Step 2: upload reference face if present.
        string? refFile = null;
        var refSourcePath = c.LocalFilePath ?? c.ReferenceImagePath;
        if (!string.IsNullOrWhiteSpace(refSourcePath) && File.Exists(refSourcePath))
        {
            try
            {
                var bytes = await File.ReadAllBytesAsync(refSourcePath, ct).ConfigureAwait(false);
                var fn = $"charref_{c.CharacterId}_{Path.GetFileName(refSourcePath)}";
                refFile = await _comfy.UploadImageAsync(bytes, fn, ct).ConfigureAwait(false);
                _log.LogInformation("ComfyUI: uploaded face ref for {Name} as {File}", c.Name, refFile);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "ComfyUI: face ref upload failed; continuing without IPAdapter.");
            }
        }

        // Step 3: build + submit workflow.
        var wf = CharacterPortraitWorkflow.Build(new CharacterPortraitWorkflowInput
        {
            PositivePrompt = positive,
            NegativePrompt = negative,
            Seed = seed == 0 ? Random.Shared.NextInt64(1, long.MaxValue) : seed,
            CheckpointFileName = _opts.SdxlCheckpoint,
            LoraFileName = loraFileName,
            FaceReferenceFileName = refFile,
            IpAdapterFaceIdModel = _opts.IpAdapterFaceIdModel,
            IpAdapterClipVision  = _opts.IpAdapterClipVision,
            FilenamePrefix = $"bharat_char_{c.CharacterId}"
        });

        var submit = await _comfy.SubmitWorkflowAsync(wf, ct).ConfigureAwait(false);
        _log.LogInformation("ComfyUI: submitted prompt {PromptId} for {Name}", submit.PromptId, c.Name);

        var outputs = await _comfy.WaitForCompletionAsync(submit.PromptId, ct).ConfigureAwait(false);
        if (outputs.Error is not null || outputs.Images.Count == 0)
            throw new InvalidOperationException(
                $"ComfyUI workflow failed for {c.Name}. Error: {outputs.Error ?? "no images returned"}.");

        // Step 4: download first image and persist.
        var first = outputs.Images[0];
        var pngBytes = await _comfy.DownloadOutputAsync(first.FileName, first.SubFolder, first.Type, ct)
            .ConfigureAwait(false);

        var characterFolder = Path.Combine(_opts.MediaBasePath, "characters", c.CharacterId);
        Directory.CreateDirectory(characterFolder);
        var localFile = Path.Combine(characterFolder,
            $"{Path.GetFileNameWithoutExtension(first.FileName)}_{seed}.png");
        await File.WriteAllBytesAsync(localFile, pngBytes, ct).ConfigureAwait(false);

        var publicUrl = $"/media/characters/{c.CharacterId}/{Path.GetFileName(localFile)}";
        return new CharacterReferenceResult
        {
            CharacterId = c.CharacterId,
            ReferenceImageUrl = publicUrl,
            LocalFilePath = localFile,
            ImageBytes = pngBytes
        };
    }
}
