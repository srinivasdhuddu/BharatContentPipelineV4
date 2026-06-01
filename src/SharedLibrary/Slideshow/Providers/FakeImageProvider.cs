using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.Slideshow.Providers;

/// <summary>
/// INNOVATION-LOCK Phase 1.4 — fake / offline image provider used by
/// integration tests and CI. Generates a deterministic synthetic PNG-like
/// byte payload from the cache key so end-to-end pipeline tests can run
/// without external image APIs. Real providers (DALL-E, SDXL, Imagen)
/// implement IImageProvider with the same cache-key contract.
/// </summary>
public sealed class FakeImageProvider : IImageProvider
{
    private readonly ConcurrentDictionary<string, byte[]> _cache = new();

    public Task<ImageRenderResult> RenderAsync(ImageRenderRequest request, CancellationToken ct = default)
    {
        var key = ImageCacheKey.Compute(request);
        bool cached = _cache.ContainsKey(key);
        var bytes = _cache.GetOrAdd(key, k => SynthPng(k, request.Width, request.Height));
        return Task.FromResult(new ImageRenderResult(
            PngBytes: bytes,
            CacheKey: key,
            FromCache: cached,
            Reason: ImageCacheKey.Reason(request, key, cached)));
    }

    private static byte[] SynthPng(string key, int w, int h)
    {
        // Synthetic deterministic byte payload. Header "FAKEPNG\0" + key + dims +
        // a 32-byte rolling hash body, padded to a stable size.
        const int bodyLen = 256;
        var buf = new byte[8 + 32 + 8 + bodyLen];
        Span<byte> sp = buf;
        System.Text.Encoding.ASCII.GetBytes("FAKEPNG\0").CopyTo(sp);
        var keyBytes = Convert.FromHexString(key);
        keyBytes.AsSpan(0, Math.Min(32, keyBytes.Length)).CopyTo(sp[8..]);
        BitConverter.TryWriteBytes(sp[40..], w);
        BitConverter.TryWriteBytes(sp[44..], h);
        // Deterministic body via repeated key xor.
        for (int i = 0; i < bodyLen; i++) buf[48 + i] = (byte)(keyBytes[i % keyBytes.Length] ^ (byte)(i & 0xFF));
        return buf;
    }
}
