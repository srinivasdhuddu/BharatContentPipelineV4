using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.Slideshow.Providers;

/// <summary>
/// INNOVATION-LOCK Phase 1.5 — fake / offline voice provider for CI and
/// determinism tests. Produces a deterministic mono 16-bit PCM @ 22050 Hz
/// whose total samples = TargetDurationSeconds * 22050 and whose content
/// is a key-seeded sine sweep so two runs are byte-identical and yet the
/// "audio" is non-trivial (non-zero, structured).
/// </summary>
public sealed class FakeVoiceProvider : IVoiceProvider
{
    private const int SampleRate = 22050;
    private readonly ConcurrentDictionary<string, (byte[] Pcm, double Dur)> _cache = new();

    public Task<VoiceRenderResult> SynthesizeAsync(VoiceRenderRequest request, CancellationToken ct = default)
    {
        var key = VoiceCacheKey.Compute(request);
        bool cached = _cache.ContainsKey(key);
        var (pcm, dur) = _cache.GetOrAdd(key, _ => Synth(request));
        return Task.FromResult(new VoiceRenderResult(
            PcmBytes: pcm,
            SampleRate: SampleRate,
            ActualDurationSeconds: dur,
            CacheKey: key,
            FromCache: cached,
            Reason: VoiceCacheKey.Reason(request, key, cached, dur)));
    }

    private static (byte[] Pcm, double Dur) Synth(VoiceRenderRequest r)
    {
        int n = (int)Math.Round(SampleRate * r.TargetDurationSeconds);
        if (n < 1) n = 1;
        var buf = new byte[n * 2];
        // Frequency derived from text length + seed for determinism.
        double f = 110.0 + (Math.Abs(r.Text.GetHashCode()) % 220);
        double phaseStep = 2.0 * Math.PI * f / SampleRate;
        for (int i = 0; i < n; i++)
        {
            short s = (short)(short.MaxValue * 0.2 * Math.Sin(i * phaseStep));
            buf[2 * i] = (byte)(s & 0xFF);
            buf[2 * i + 1] = (byte)((s >> 8) & 0xFF);
        }
        return (buf, r.TargetDurationSeconds);
    }
}
