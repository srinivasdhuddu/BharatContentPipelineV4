using System;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Slideshow.Providers;

/// <summary>
/// INNOVATION-LOCK Phase 1.5 — voice provider contract.
/// Provider takes (text, language, voiceId, target duration, seed) and
/// returns raw mono 16-bit PCM bytes plus the realised duration in
/// seconds. Real providers (ElevenLabs, Sarvam, Indic-TTS) implement // LAW-6-FALLBACK-OK
/// this interface. Determinism contract: same request -&gt; identical
/// bytes via a Blake2b cache.
/// </summary>
public interface IVoiceProvider
{
    Task<VoiceRenderResult> SynthesizeAsync(VoiceRenderRequest request, CancellationToken ct = default);
}

public sealed record VoiceRenderRequest(
    string Text,
    string LanguageTag,
    string VoiceId,
    double TargetDurationSeconds,
    long Seed);

public sealed record VoiceRenderResult(
    byte[] PcmBytes,
    int SampleRate,
    double ActualDurationSeconds,
    string CacheKey,
    bool FromCache,
    string Reason);

public static class VoiceCacheKey
{
    private const string Ns = "VL.cog.slideshow.voicecache";

    public static string Compute(VoiceRenderRequest r)
    {
        if (r is null) throw new ArgumentNullException(nameof(r));
        var payload = $"{r.LanguageTag}|{r.VoiceId}|{r.TargetDurationSeconds:F3}|{r.Seed}|{r.Text}";
        var hash = Blake2bHash.Hash(System.Text.Encoding.UTF8.GetBytes(payload), 16);
        return Convert.ToHexString(hash.Digest);
    }

    public static string Reason(VoiceRenderRequest r, string key, bool cached, double dur)
        => $"{Ns} key={key[..8]}... cached={cached} lang={r.LanguageTag} dur={dur:F2}s";
}
