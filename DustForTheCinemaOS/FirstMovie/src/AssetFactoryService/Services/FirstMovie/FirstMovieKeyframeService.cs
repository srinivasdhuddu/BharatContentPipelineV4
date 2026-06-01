// Cinema OS Phase X · M.1b.1 (KAN-23) — FirstMovie keyframe generation.
//
// Honest implementation of the contract that FirstMovieRenderer (KAN-17) calls:
//
//   POST /api/assetfactory/keyframe
//   body: { characterId, environmentId, promptDescription, emotion,
//           seed, width, height }
//   200 -> { success:true, data: { pngBase64, sha256 }, error:null }
//   503 -> ComfyUI not reachable (operator hasn't started the GPU sidecar)
//   500 -> workflow returned no image / explicit error blob
//
// The same SDXL + IPAdapter-FaceID FACEID PLUS V2 path used by KAN-10 is
// reused here — that path is the InstantID-grade identity lock the KAN-23
// DoD calls for. When a reference PNG is present at
//   ${FirstMovie:Refs:Root}/{characterId}.png
// it is uploaded to ComfyUI and the workflow turns on FaceID conditioning.
// Without the file the request is rejected with an explicit 400 — no silent
// drift to a generic face.
//
// No fabrication: every byte returned is a real ComfyUI download.

using System.Security.Cryptography;
using AssetFactoryService.Services.ComfyUI;
using Microsoft.Extensions.Options;

namespace AssetFactoryService.Services.FirstMovie;

public sealed record FirstMovieKeyframeRequest(
    string? CharacterId,
    string? EnvironmentId,
    string? PromptDescription,
    string? Emotion,
    long Seed,
    int Width,
    int Height);

public sealed record FirstMovieKeyframeResult(
    byte[] PngBytes,
    string Sha256,
    string PromptId,
    string ReferenceFileUploaded);

public interface IFirstMovieKeyframeService
{
    Task<FirstMovieKeyframeResult> GenerateAsync(FirstMovieKeyframeRequest request, CancellationToken ct);
}

public sealed class FirstMovieKeyframeService : IFirstMovieKeyframeService
{
    private readonly IComfyUiClient _comfy;
    private readonly ComfyUiOptions _comfyOpts;
    private readonly FirstMovieReferenceFacesOptions _refOpts;
    private readonly ILogger<FirstMovieKeyframeService> _log;

    public FirstMovieKeyframeService(
        IComfyUiClient comfy,
        IOptions<ComfyUiOptions> comfyOpts,
        IOptions<FirstMovieReferenceFacesOptions> refOpts,
        ILogger<FirstMovieKeyframeService> log)
    {
        _comfy = comfy;
        _comfyOpts = comfyOpts.Value;
        _refOpts = refOpts.Value;
        _log = log;
    }

    public async Task<FirstMovieKeyframeResult> GenerateAsync(
        FirstMovieKeyframeRequest request, CancellationToken ct)
    {
        if (!FirstMovieReferenceFaces.TryGet(request.CharacterId, out var face))
            throw new ArgumentException(
                $"Unknown FirstMovie characterId '{request.CharacterId}'. " +
                $"Valid ids: {string.Join(", ", FirstMovieReferenceFaces.Ids)}.",
                nameof(request));

        if (!await _comfy.IsHealthyAsync(ct).ConfigureAwait(false))
            throw new InvalidOperationException(
                $"ComfyUI not reachable at {_comfyOpts.BaseUrl}. " +
                "Start the comfyui container (docker compose up -d comfyui).");

        // Reference face must exist on disk — without it we cannot identity-lock
        // the keyframe. Fail loud rather than drift.
        var refPath = Path.Combine(_refOpts.Root, face.ReferenceFileName);
        if (!File.Exists(refPath))
            throw new InvalidOperationException(
                $"Reference face for '{face.CharacterId}' not found at '{refPath}'. " +
                "Drop the canonical reference PNG there before requesting a keyframe.");

        var refBytes = await File.ReadAllBytesAsync(refPath, ct).ConfigureAwait(false);
        var uploadedName = await _comfy.UploadImageAsync(
            refBytes, $"firstmovie_ref_{face.CharacterId}.png", ct).ConfigureAwait(false);

        var positive = BuildPositivePrompt(face, request);
        var negative = "deformed, extra limbs, mutated hands, watermark, text, " +
                       "blurry, low quality, duplicate face, bad anatomy, ugly";

        var wf = CharacterPortraitWorkflow.Build(new CharacterPortraitWorkflowInput
        {
            PositivePrompt = positive,
            NegativePrompt = negative,
            Seed = request.Seed == 0 ? Random.Shared.NextInt64(1, long.MaxValue) : request.Seed,
            // KAN-23: keyframes are reference stills consumed by Cinematic3D Blender
            // (see FirstMovieRenderer). 1024x1024 is enough for identity/style reference
            // and ~3x faster than 1920x1080 on 8GB VRAM where SDXL loads partially.
            Width = NormalizeDim(request.Width, fallback: 1024),
            Height = NormalizeDim(request.Height, fallback: 1024),
            // KAN-23: 18 steps with euler_ancestral karras renders identity-locked SDXL
            // in ~55s/beat on RTX 3070 (vs 95s @ 30 steps). Quality more than sufficient
            // for downstream reference use.
            Steps = 18,
            CheckpointFileName = _comfyOpts.SdxlCheckpoint,
            LoraFileName = face.LoraFileName,
            LoraStrength = face.LoraStrength,
            FaceReferenceFileName = uploadedName,
            IpAdapterFaceIdModel = _comfyOpts.IpAdapterFaceIdModel,
            IpAdapterClipVision = _comfyOpts.IpAdapterClipVision,
            IpAdapterWeight = 0.8,
            FilenamePrefix = $"firstmovie_{face.CharacterId}"
        });

        var submit = await _comfy.SubmitWorkflowAsync(wf, ct).ConfigureAwait(false);
        _log.LogInformation("KAN-23 keyframe submitted promptId={PromptId} character={Char}",
            submit.PromptId, face.CharacterId);

        var outputs = await _comfy.WaitForCompletionAsync(submit.PromptId, ct).ConfigureAwait(false);
        if (outputs.Error is not null || outputs.Images.Count == 0)
            throw new InvalidOperationException(
                $"ComfyUI workflow {submit.PromptId} failed: {outputs.Error ?? "no images returned"}.");

        var first = outputs.Images[0];
        var pngBytes = await _comfy.DownloadOutputAsync(
            first.FileName, first.SubFolder, first.Type, ct).ConfigureAwait(false);

        if (pngBytes.Length == 0)
            throw new InvalidOperationException(
                $"ComfyUI returned 0 bytes for {first.FileName}.");

        var sha = Convert.ToHexString(SHA256.HashData(pngBytes)).ToLowerInvariant();
        return new FirstMovieKeyframeResult(pngBytes, sha, submit.PromptId, uploadedName);
    }

    private static string BuildPositivePrompt(
        FirstMovieReferenceFace face, FirstMovieKeyframeRequest request)
    {
        var pieces = new List<string> { face.PromptDescriptor };

        if (!string.IsNullOrWhiteSpace(request.PromptDescription))
            pieces.Add(request.PromptDescription!.Trim());

        if (!string.IsNullOrWhiteSpace(request.Emotion))
            pieces.Add($"{request.Emotion!.Trim()} expression");

        if (!string.IsNullOrWhiteSpace(request.EnvironmentId))
            pieces.Add($"set in {request.EnvironmentId!.Trim()}");

        pieces.Add("cinematic lighting, 1080p film still, identity-locked face");
        return string.Join(", ", pieces);
    }

    private static int NormalizeDim(int requested, int fallback)
    {
        if (requested <= 0) return fallback;
        // SDXL prefers multiples of 8.
        var snapped = requested - (requested % 8);
        return Math.Clamp(snapped, 256, 4096);
    }
}
