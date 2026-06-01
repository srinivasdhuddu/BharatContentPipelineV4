using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;

namespace BharatBenchmarks;

/// <summary>
/// PERF.2 — Landmark morph interpolator.  Budget: ≤ 6 ms mean for 478 landmarks
/// × 24 keyframes.  Real implementation lives in
/// <c>CinematicRenderService.LandmarkMorphInterpolator</c>; benchmark uses a
/// straight-line linear blend over float[] arrays of the same shape.
/// </summary>
[MemoryDiagnoser]
[SimpleJob(RuntimeMoniker.Net100, warmupCount: 3, iterationCount: 5)]
public class LandmarkMorphBench
{
    private const int Landmarks = 478;
    private const int Keyframes = 24;

    private float[] _from = default!;
    private float[] _to = default!;
    private float[] _scratch = default!;

    [GlobalSetup]
    public void Setup()
    {
        _from = new float[Landmarks * 3];
        _to = new float[Landmarks * 3];
        _scratch = new float[Landmarks * 3];
        for (var i = 0; i < _from.Length; i++)
        {
            _from[i] = (float)((i * 0.131) % 1.0);
            _to[i] = (float)((i * 0.317) % 1.0);
        }
    }

    [Benchmark(Baseline = true)]
    public float Interpolate()
    {
        float sum = 0f;
        for (var k = 0; k < Keyframes; k++)
        {
            var t = k / (float)(Keyframes - 1);
            for (var i = 0; i < _from.Length; i++)
                _scratch[i] = _from[i] + (_to[i] - _from[i]) * t;
            sum += _scratch[0];
        }
        return sum;
    }
}
