// AL5 — Asset Library v2 · CLIP cosine contracts.
//
// Surface for CLIP-text/image embeddings used by ClipCosineFinder.  Pure
// data + interfaces — no IO, no model load.  ONNX wiring lives in a
// separate concrete (LocalClipEmbedder); tests use a deterministic stub.
//
// All embeddings are L2-normalised, dim=512.  Cosine = dot product because
// of the normalisation.  Reason-trace Ns="asset.search.clip" anchors AL5.
//
// Sealed records, primary-ctor only.  Pure-static helpers.

using System;
using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Assets.V2.Clip;

/// <summary>
/// One L2-normalised CLIP embedding.  <see cref="Vector"/> length must equal
/// <see cref="Dimension"/> (512).  Construction does NOT validate norm — the
/// embedder owns that contract.  Use <see cref="ClipMath.Cosine"/> to compare.
/// </summary>
public sealed record ClipEmbedding(ImmutableArray<float> Vector)
{
    /// <summary>Locked CLIP-ViT-B/32 dimensionality.</summary>
    public const int Dimension = 512;
}

/// <summary>
/// Stateless embedder.  Production wires ONNX-Runtime; tests use a
/// deterministic hash-stub (<see cref="LocalClipEmbedder"/>).
/// Ns="asset.search.clip.embed".
/// </summary>
public interface IClipEmbedder
{
    /// <summary>Embed a free-text query (the spec → text rendering).</summary>
    ClipEmbedding EmbedText(string text);
}

/// <summary>
/// Read-only store of pre-computed asset embeddings (the AL5 backfill writes
/// these).  Production uses a sha-keyed parquet/sqlite blob; tests pass an
/// in-memory dict.  Ns="asset.search.clip.store".
/// </summary>
public interface IClipEmbeddingStore
{
    /// <summary>
    /// Returns the embedding for the asset, or null when the backfill has
    /// not yet covered it.  Cosine finder treats absence as score=0
    /// (never throws — promote-only contract requires graceful degrade).
    /// </summary>
    ClipEmbedding? TryGet(Guid assetId);

    /// <summary>
    /// Total number of assets covered by the store.  Used by the finder
    /// reason-trace to report coverage honestly.
    /// </summary>
    int Count { get; }
}

/// <summary>
/// Vector helpers — pure-static, allocation-free.  Ns="asset.search.clip.math".
/// </summary>
public static class ClipMath
{
    /// <summary>L2-normalise an in-place float buffer.  Returns the original norm.</summary>
    public static double L2Normalise(Span<float> v)
    {
        double sum = 0;
        for (int i = 0; i < v.Length; i++) sum += (double)v[i] * v[i];
        double norm = Math.Sqrt(sum);
        if (norm <= double.Epsilon) return 0d;
        float inv = (float)(1.0 / norm);
        for (int i = 0; i < v.Length; i++) v[i] *= inv;
        return norm;
    }

    /// <summary>
    /// Cosine similarity between two L2-normalised vectors of equal length
    /// = dot product clamped to [-1, +1].  Throws on length mismatch
    /// (this is a programmer error, not a runtime condition).
    /// </summary>
    public static double Cosine(ImmutableArray<float> a, ImmutableArray<float> b)
    {
        if (a.IsDefaultOrEmpty || b.IsDefaultOrEmpty) return 0d;
        if (a.Length != b.Length)
            throw new ArgumentException(
                $"asset.search.clip.math: dim mismatch {a.Length} vs {b.Length}");
        double dot = 0;
        for (int i = 0; i < a.Length; i++) dot += (double)a[i] * b[i];
        if (dot > 1d) dot = 1d;
        else if (dot < -1d) dot = -1d;
        return dot;
    }
}
