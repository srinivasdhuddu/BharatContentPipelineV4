using System;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Slideshow.Providers;

/// <summary>
/// INNOVATION-LOCK Phase 1.4 — image provider contract.
/// A provider takes a deterministic prompt + seed and returns raw image
/// bytes. Implementations MUST be referentially transparent: same prompt
/// + same seed -&gt; identical bytes. Real providers achieve this via a
/// content-addressable cache keyed by Blake2b(prompt || seed).
/// </summary>
public interface IImageProvider
{
    Task<ImageRenderResult> RenderAsync(ImageRenderRequest request, CancellationToken ct = default);
}

public sealed record ImageRenderRequest(
    string PromptSeed,
    string Prompt,
    int Width,
    int Height,
    string StyleTag,
    long Seed);

public sealed record ImageRenderResult(
    byte[] PngBytes,
    string CacheKey,
    bool FromCache,
    string Reason);

public static class ImageCacheKey
{
    private const string Ns = "VL.cog.slideshow.imgcache";

    public static string Compute(ImageRenderRequest r)
    {
        if (r is null) throw new ArgumentNullException(nameof(r));
        var payload = $"{r.PromptSeed}|{r.Prompt}|{r.Width}x{r.Height}|{r.StyleTag}|{r.Seed}";
        var hash = Blake2bHash.Hash(System.Text.Encoding.UTF8.GetBytes(payload), 16);
        return Convert.ToHexString(hash.Digest);
    }

    public static string Reason(ImageRenderRequest r, string key, bool cached)
        => $"{Ns} key={key[..8]}... cached={cached} {r.Width}x{r.Height} style={r.StyleTag}";
}
