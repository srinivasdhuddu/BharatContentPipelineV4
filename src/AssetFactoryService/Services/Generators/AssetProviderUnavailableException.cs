using System;

namespace AssetFactoryService.Services.Generators;

/// <summary>
/// RCOS-INFRA-3 — Honest-failure signal raised by an
/// <see cref="IAssetGenerator"/> when its configured external provider
/// (ComfyUI / GPTImage / Pixabay / Sarvam / …) is not configured or not
/// reachable for this request.
///
/// <para>
/// Charter rule #12 (truthful verdicts): the asset pipeline MUST catch
/// this, sign a <c>cinema.asset.provider.unavailable.v1</c> receipt via
/// the L1 <c>IReceiptBus</c>, and fail the job — NEVER produce a fake
/// success with synthetic bytes.
/// </para>
///
/// <para>
/// <see cref="Category"/> is the <c>FactoryRequest.Category</c> (image /
/// video / voice / sprite / …). <see cref="ProviderId"/> is the provider
/// short id (e.g. <c>"comfyui"</c>, <c>"pixabay-video"</c>,
/// <c>"sarvam-tts"</c>, or <c>"none"</c> when no provider is configured).
/// <see cref="ReasonCode"/> is a stable short code suitable for receipt
/// reason-traces (e.g. <c>"not_configured"</c>, <c>"unreachable"</c>,
/// <c>"auth_missing"</c>, <c>"generic_text2img_not_wired"</c>).
/// </para>
/// </summary>
public sealed class AssetProviderUnavailableException : Exception
{
    public string Category { get; }
    public string ProviderId { get; }
    public string ReasonCode { get; }

    public AssetProviderUnavailableException(
        string category,
        string providerId,
        string reasonCode,
        string message)
        : base(message)
    {
        Category   = category   ?? "unknown";
        ProviderId = providerId ?? "none";
        ReasonCode = reasonCode ?? "unknown";
    }
}
