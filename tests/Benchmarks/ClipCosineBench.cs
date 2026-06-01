using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;

namespace BharatBenchmarks;

/// <summary>
/// PERF.2 — CLIP-cosine top-k similarity search.  Budget: ≤ 9 ms mean for
/// 10 000 vectors of dim 512, k = 8.  Real implementation lives in
/// <c>SharedLibrary/AssetIntelligence/ClipIndex</c> (lands at AI.0); the
/// benchmark exercises the same brute-force ranking shape used in
/// AssetReuseHit (S03) and the Asset Library "similar" feature (UX.B).
/// </summary>
[MemoryDiagnoser]
[SimpleJob(RuntimeMoniker.Net100, warmupCount: 3, iterationCount: 5)]
public class ClipCosineBench
{
    private const int Dim = 512;
    private const int Count = 10_000;
    private const int K = 8;

    private float[] _query = default!;
    private float[][] _corpus = default!;

    [GlobalSetup]
    public void Setup()
    {
        var rng = new System.Random(seed: 17);
        _query = NewVec(rng);
        _corpus = new float[Count][];
        for (var i = 0; i < Count; i++) _corpus[i] = NewVec(rng);

        static float[] NewVec(System.Random r)
        {
            var v = new float[Dim];
            float norm = 0f;
            for (var d = 0; d < Dim; d++)
            {
                v[d] = (float)(r.NextDouble() - 0.5);
                norm += v[d] * v[d];
            }
            norm = (float)System.Math.Sqrt(norm);
            for (var d = 0; d < Dim; d++) v[d] /= norm;
            return v;
        }
    }

    [Benchmark(Baseline = true)]
    public float TopK()
    {
        // Min-heap-of-K via a simple array; size K is tiny (8) so linear-scan is fine.
        Span<float> best = stackalloc float[K];
        for (var i = 0; i < K; i++) best[i] = float.NegativeInfinity;

        for (var c = 0; c < _corpus.Length; c++)
        {
            var v = _corpus[c];
            float dot = 0f;
            for (var d = 0; d < Dim; d++) dot += v[d] * _query[d];
            if (dot > best[0])
            {
                best[0] = dot;
                // Re-bubble the smallest to slot 0.
                for (var j = 1; j < K; j++)
                    if (best[j] < best[0]) (best[0], best[j]) = (best[j], best[0]);
            }
        }
        return best[0];
    }
}
