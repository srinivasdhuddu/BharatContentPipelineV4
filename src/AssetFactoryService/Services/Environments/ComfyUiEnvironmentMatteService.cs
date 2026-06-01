// Cinema OS A.6 (KAN-6) — Environment matte painting service.
//
// Drives ComfyUI to produce wide cinematic landscape mattes (1920x1088 SDXL)
// for environment templates. Reuses CharacterPortraitWorkflow with
// FaceReferenceFileName = null so the IPAdapter-FaceID branch is skipped.
//
// Failure modes mirror ComfyUiCharacterImageService — InvalidOperationException
// when ComfyUI is unreachable or the workflow returns no image.

using System.Text.Json;
using AssetFactoryService.Services.ComfyUI;
using Microsoft.Extensions.Options;

namespace AssetFactoryService.Services.Environments;

public sealed class EnvironmentMatteOptions
{
    /// <summary>Output media path inside the container — written to <c>{Root}/environments/{envId}/</c>.</summary>
    public string MediaBasePath { get; set; } = "/app/media";
    public int Width  { get; set; } = 1920;
    public int Height { get; set; } = 1088;     // 16:9 nudged to 64-multiple for SDXL
    public int Steps  { get; set; } = 32;
    public double Cfg { get; set; } = 6.5;
    public string Sampler { get; set; } = "dpmpp_2m";
    public string Scheduler { get; set; } = "karras";
}

public sealed record EnvironmentMatteResult(
    string EnvId,
    int Index,
    string LocalFilePath,
    string PublicUrl,
    long Seed,
    string Prompt);

public interface IEnvironmentMatteService
{
    Task<EnvironmentMatteResult> GenerateAsync(
        string envId,
        int index,
        string positivePrompt,
        string? loraFileName,
        long seed,
        CancellationToken ct);
}

public sealed class ComfyUiEnvironmentMatteService : IEnvironmentMatteService
{
    private readonly IComfyUiClient _comfy;
    private readonly ComfyUiOptions _comfyOpts;
    private readonly EnvironmentMatteOptions _matteOpts;
    private readonly ILogger<ComfyUiEnvironmentMatteService> _log;

    public ComfyUiEnvironmentMatteService(
        IComfyUiClient comfy,
        IOptions<ComfyUiOptions> comfyOpts,
        IOptions<EnvironmentMatteOptions> matteOpts,
        ILogger<ComfyUiEnvironmentMatteService> log)
    {
        _comfy = comfy;
        _comfyOpts = comfyOpts.Value;
        _matteOpts = matteOpts.Value;
        _log = log;
    }

    public async Task<EnvironmentMatteResult> GenerateAsync(
        string envId,
        int index,
        string positivePrompt,
        string? loraFileName,
        long seed,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(envId))
            throw new ArgumentException("envId required", nameof(envId));
        if (string.IsNullOrWhiteSpace(positivePrompt))
            throw new ArgumentException("positivePrompt required", nameof(positivePrompt));

        if (!await _comfy.IsHealthyAsync(ct).ConfigureAwait(false))
            throw new InvalidOperationException(
                $"ComfyUI not reachable at {_comfyOpts.BaseUrl}. Start the comfyui container before requesting mattes.");

        var negative = string.Join(", ", new[]
        {
            "low quality", "blurry", "watermark", "text", "people", "characters",
            "deformed perspective", "stretched", "duplicate"
        });

        var resolvedSeed = seed == 0 ? Random.Shared.NextInt64(1, long.MaxValue) : seed;
        var wf = CharacterPortraitWorkflow.Build(new CharacterPortraitWorkflowInput
        {
            PositivePrompt = positivePrompt,
            NegativePrompt = negative,
            Seed = resolvedSeed,
            Width = _matteOpts.Width,
            Height = _matteOpts.Height,
            Steps = _matteOpts.Steps,
            Cfg = _matteOpts.Cfg,
            SamplerName = _matteOpts.Sampler,
            Scheduler = _matteOpts.Scheduler,
            CheckpointFileName = _comfyOpts.SdxlCheckpoint,
            LoraFileName = loraFileName,
            FaceReferenceFileName = null,                 // landscape — no IPAdapter
            FilenamePrefix = $"bharat_env_{envId}_{index}"
        });

        var submit = await _comfy.SubmitWorkflowAsync(wf, ct).ConfigureAwait(false);
        _log.LogInformation("ComfyUI: env matte submitted promptId={PromptId} envId={EnvId} idx={Idx}",
            submit.PromptId, envId, index);

        var outputs = await _comfy.WaitForCompletionAsync(submit.PromptId, ct).ConfigureAwait(false);
        if (outputs.Error is not null || outputs.Images.Count == 0)
            throw new InvalidOperationException(
                $"ComfyUI matte workflow failed for {envId}#{index}: {outputs.Error ?? "no images returned"}.");

        var first = outputs.Images[0];
        var pngBytes = await _comfy.DownloadOutputAsync(first.FileName, first.SubFolder, first.Type, ct)
            .ConfigureAwait(false);

        var folder = Path.Combine(_matteOpts.MediaBasePath, "environments", envId);
        Directory.CreateDirectory(folder);
        var localFile = Path.Combine(folder, $"matte_{index:00}.png");
        await File.WriteAllBytesAsync(localFile, pngBytes, ct).ConfigureAwait(false);

        var publicUrl = $"/media/environments/{envId}/matte_{index:00}.png";
        return new EnvironmentMatteResult(envId, index, localFile, publicUrl, resolvedSeed, positivePrompt);
    }
}
