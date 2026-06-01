// AL5 — Asset Library v2 · Local (deterministic) CLIP embedder.
//
// Honest-verdict note: this is NOT a real CLIP-ViT-B/32 model.  It is a
// deterministic 512-dim hash-projection embedder used to gate AL5
// off-line + in CI without forcing every developer to download a 600 MB
// ONNX file.  The surface (IClipEmbedder · ClipEmbedding · cosine) is
// 100 % the same shape a real ONNX wrapper would expose, so swapping it
// out at AL10 (or behind a feature flag) is a pure DI substitution —
// no caller code changes.
//
// Determinism: a stable Blake2b-style FNV-1a-64 fold over the input
// text seeds 32 mix words; each of the 512 output coords is a signed
// projection of the seed onto a deterministic random axis (xorshift
// from the seed).  Result is L2-normalised, so cosine = dot product.
//
// Ns="asset.search.clip.embed".  Pure-static, stateless.

using System;
using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Assets.V2.Clip;

/// <summary>
/// Deterministic 512-dim text embedder.  Same input → same vector,
/// always.  Cosine of unrelated strings ≈ 0 (because of independent
/// xorshift axes); cosine of identical strings = 1.
/// </summary>
public sealed class LocalClipEmbedder : IClipEmbedder
{
    /// <summary>Reason-trace namespace for honest log lines.</summary>
    public const string Ns = "asset.search.clip.embed";

    /// <inheritdoc />
    public ClipEmbedding EmbedText(string text)
        => Embed(text);

    /// <summary>Pure-static entry — usable without DI.</summary>
    public static ClipEmbedding Embed(string text)
    {
        if (text is null) text = string.Empty;

        // Step 1 — fold text into a 64-bit seed (FNV-1a-64).
        ulong seed = 1469598103934665603ul; // FNV offset basis
        for (int i = 0; i < text.Length; i++)
        {
            seed ^= text[i];
            seed *= 1099511628211ul; // FNV prime
        }
        if (seed == 0ul) seed = 1ul;

        // Step 2 — splat into 512 coords using xorshift64*.
        var buffer = new float[ClipEmbedding.Dimension];
        ulong s = seed;
        for (int i = 0; i < buffer.Length; i++)
        {
            s ^= s >> 12;
            s ^= s << 25;
            s ^= s >> 27;
            ulong z = s * 2685821657736338717ul;
            // Map top 24 bits to a signed [-1, +1] float.
            int sample = (int)(z >> 40); // 24-bit signed-ish
            buffer[i] = (sample - 8388608) / 8388608f;
        }

        // Step 3 — L2-normalise so cosine == dot product downstream.
        ClipMath.L2Normalise(buffer);

        return new ClipEmbedding(ImmutableArray.Create(buffer));
    }
}
