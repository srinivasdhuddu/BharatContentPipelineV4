// RCOS-INFRA-3 (KAN-347) — Cinema OS voice provider contract.
//
// Real Cinema OS narrates with EMOTION + CHARACTER + NATIVITY context,
// not stock music. This interface is the asset-factory-facing seam onto
// the cinema voice pipeline (Sarvam Bulbul backed by VoiceService).
//
// Until the cross-service bridge from AssetFactoryService into
// VoiceService is wired, the default registration is
// <see cref="NotWiredCinemaVoiceProvider"/> which throws an actionable
// exception. The asset factory catches it and signs a
// cinema.asset.provider.unavailable.v1 receipt — never a fake success.

namespace SharedLibrary.Cinematic;

/// <summary>
/// What Cinema OS asks the voice provider for. Carries the cinematic
/// context the provider needs to drive emotion-aware synthesis.
/// </summary>
public sealed record CinemaVoiceRequest(
    string PlanItemId,
    string CharacterName,
    string? Nativity,
    string? Behavior,
    string LanguageBcp47,         // e.g. "en-IN", "hi-IN", "ta-IN" — Sarvam-resolvable
    string Text,                  // already-localised narration
    string? EmotionTag,           // e.g. "calm", "fierce", "lament"
    long Seed);

/// <summary>
/// Cinema OS voice provider. Implementations MUST be deterministic in
/// (request, seed) and MUST surface synth failure as an exception (never
/// a fake-success empty payload).
/// </summary>
public interface ICinemaVoiceProvider
{
    /// <summary>Wav/mpeg bytes + media type. SHA-256 hashed by the caller.</summary>
    Task<CinemaVoiceResult> SynthesiseAsync(CinemaVoiceRequest req, CancellationToken ct);
}

public sealed record CinemaVoiceResult(
    string MediaType,             // e.g. "audio/mpeg"
    byte[] Payload);

/// <summary>
/// Default registration until the AssetFactoryService → VoiceService
/// (Sarvam Bulbul) bridge lands as its own epic. Throws
/// <see cref="NotSupportedException"/> so the asset factory's honest-
/// failure path engages and a signed receipt is emitted.
/// </summary>
public sealed class NotWiredCinemaVoiceProvider : ICinemaVoiceProvider
{
    public Task<CinemaVoiceResult> SynthesiseAsync(CinemaVoiceRequest req, CancellationToken ct)
        => throw new NotSupportedException(
            "ICinemaVoiceProvider is not wired in this service. " +
            $"PlanItem {req.PlanItemId} character '{req.CharacterName}' " +
            $"lang={req.LanguageBcp47} emotion={req.EmotionTag ?? "-"}. " +
            "Real Cinema OS narration uses Sarvam Bulbul via VoiceService; " +
            "the asset-factory→voice-service bridge is a follow-up epic. " +
            "Until then, the asset factory will emit a signed " +
            "cinema.asset.provider.unavailable.v1 receipt and fail the job.");
}
