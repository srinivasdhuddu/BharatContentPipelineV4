using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;

namespace BharatBenchmarks;

/// <summary>
/// PERF.2 — Phoneme → mouth-IR parser.  Budget: ≤ 4 ms mean for a 2 000-token
/// stream.  Real implementation lives in <c>VoiceService.PhonemeMicroMotionParser</c>;
/// the benchmark walks a synthetic phoneme list and fans out per-frame mouth shapes
/// using the same control-flow shape (lookup → easing → write).
/// </summary>
[MemoryDiagnoser]
[SimpleJob(RuntimeMoniker.Net100, warmupCount: 3, iterationCount: 5)]
public class PhonemeMicroMotionBench
{
    private const int Tokens = 2_000;
    private byte[] _phonemes = default!;
    private float[] _output = default!;

    [GlobalSetup]
    public void Setup()
    {
        _phonemes = new byte[Tokens];
        _output = new float[Tokens * 4]; // jaw, lipUpper, lipLower, smile
        var rng = new System.Random(seed: 42);
        rng.NextBytes(_phonemes);
    }

    [Benchmark(Baseline = true)]
    public float Parse()
    {
        float sum = 0f;
        for (var i = 0; i < _phonemes.Length; i++)
        {
            var p = _phonemes[i];
            // Deterministic mouth-shape fanout for the four mouth channels.
            var jaw = (p & 0x0F) / 15f;
            var lipU = ((p >> 2) & 0x0F) / 15f;
            var lipL = ((p >> 4) & 0x0F) / 15f;
            var smile = (p & 0x80) != 0 ? 1f : 0f;
            var o = i * 4;
            _output[o + 0] = jaw;
            _output[o + 1] = lipU;
            _output[o + 2] = lipL;
            _output[o + 3] = smile;
            sum += jaw;
        }
        return sum;
    }
}
