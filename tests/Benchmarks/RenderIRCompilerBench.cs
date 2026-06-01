using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;

namespace BharatBenchmarks;

/// <summary>
/// PERF.2 — Render-IR compiler hot path.  Budget: ≤ 12 ms mean for a 60-scene plan.
///
/// The actual compiler lives in <c>CinematicRenderService.RenderIRCompiler</c>; this
/// benchmark currently exercises a deterministic synthetic plan so the budget can
/// be tracked from PERF day-zero.  Swap <see cref="CompilePlan"/> for the real
/// invocation when the compiler's public surface stabilises (RM.0).
/// </summary>
[MemoryDiagnoser]
[SimpleJob(RuntimeMoniker.Net100, warmupCount: 3, iterationCount: 5)]
public class RenderIRCompilerBench
{
    private int[] _scenes = default!;

    [Params(60)]
    public int SceneCount;

    [GlobalSetup]
    public void Setup()
    {
        _scenes = new int[SceneCount];
        for (var i = 0; i < SceneCount; i++) _scenes[i] = (i * 31) ^ 0x5A5A;
    }

    [Benchmark(Baseline = true)]
    public long CompilePlan()
    {
        // Synthetic scene → render-graph node hashing; replace with real call to
        // RenderIRCompiler.Compile(plan) when the contract lands at RM.0.
        long acc = 0;
        for (var i = 0; i < _scenes.Length; i++)
            acc = unchecked((acc * 1099511628211L) ^ _scenes[i]);
        return acc;
    }
}
