// Bharat Cinema OS · N31 Wave N31.2 — Deterministic RowId Allocator lock-gate.
//
// Phase-V Cat-B determinism remediation: proves the new
// `DeterministicRowIdAllocator` is pure-deterministic, that IntelSeed
// composers now produce byte-identical RowIds across re-runs, and that
// the `src/SharedLibrary/Intelligence/Seed/` tree contains ZERO
// `Guid.NewGuid()` calls.
//
// Env flag: RUN_N31_2_ROWID_LOCK=1
//
// Ns: cinema.determinism.rowid.lock

using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Determinism.V1;
using SharedLibrary.Intelligence.Seed;
using SharedLibrary.Intelligence.Seed.Stories;
using Xunit;

namespace StackDiscipline;

public sealed class DeterministicRowIdAllocatorLockGate
{
    private const string Ns = "cinema.determinism.rowid.lock";
    private const string EnvFlag = "RUN_N31_2_ROWID_LOCK";

    private static bool ShouldRun() =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string RepoRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "BharatContentPipelineV3.slnx")))
            d = d.Parent;
        if (d is null) throw new InvalidOperationException($"{Ns}:repo-root-not-found");
        return d.FullName;
    }

    // -----------------------------------------------------------------
    // G-N31-2-1 — ungated structural pins
    // -----------------------------------------------------------------
    [Fact]
    public void G_N31_2_1_AllocatorNsIsExact()
    {
        DeterministicRowIdAllocator.Ns.Should().Be("cinema.determinism.rowid");
    }

    [Fact]
    public void G_N31_2_2_AllocatorRefusesEmptyScope()
    {
        Action act = () => DeterministicRowIdAllocator.Derive(string.Empty, "key");
        act.Should().Throw<ArgumentException>().WithMessage("*scope-required*");
    }

    [Fact]
    public void G_N31_2_3_AllocatorRefusesEmptyKey()
    {
        Action act = () => DeterministicRowIdAllocator.Derive("scope", string.Empty);
        act.Should().Throw<ArgumentException>().WithMessage("*key-required*");
    }

    // -----------------------------------------------------------------
    // G-N31-2-4..N — env-gated determinism facts
    // -----------------------------------------------------------------
    [Fact]
    public void G_N31_2_4_SameInputsProduceByteIdenticalGuid()
    {
        if (!ShouldRun()) return;
        var a = DeterministicRowIdAllocator.Derive("t8/asset", "char/fisherman");
        var b = DeterministicRowIdAllocator.Derive("t8/asset", "char/fisherman");
        a.Should().Be(b);
    }

    [Fact]
    public void G_N31_2_5_DifferentScopeProducesDifferentGuid()
    {
        if (!ShouldRun()) return;
        var a = DeterministicRowIdAllocator.Derive("t8/asset", "char/fisherman");
        var b = DeterministicRowIdAllocator.Derive("t9/asset", "char/fisherman");
        a.Should().NotBe(b);
    }

    [Fact]
    public void G_N31_2_6_DifferentKeyProducesDifferentGuid()
    {
        if (!ShouldRun()) return;
        var a = DeterministicRowIdAllocator.Derive("t8/asset", "char/fisherman");
        var b = DeterministicRowIdAllocator.Derive("t8/asset", "char/child");
        a.Should().NotBe(b);
    }

    [Fact]
    public void G_N31_2_7_T7AssetGraphRowIdsAreDeterministic()
    {
        if (!ShouldRun()) return;
        var seedA = new T7KrishnaArjunaSeedFactory().Create();
        var seedB = new T7KrishnaArjunaSeedFactory().Create();
        var rowsA = seedA.BuildAssetGraph().Nodes.Select(n => n.Id).ToArray();
        var rowsB = seedB.BuildAssetGraph().Nodes.Select(n => n.Id).ToArray();
        rowsA.Should().BeEquivalentTo(rowsB, opts => opts.WithStrictOrdering());
    }

    [Fact]
    public void G_N31_2_8_T8AssetGraphRowIdsAreDeterministic()
    {
        if (!ShouldRun()) return;
        var seedA = new T8FishermanStormSeedFactory().Create();
        var seedB = new T8FishermanStormSeedFactory().Create();
        var rowsA = seedA.BuildAssetGraph().Nodes.Select(n => n.Id).ToArray();
        var rowsB = seedB.BuildAssetGraph().Nodes.Select(n => n.Id).ToArray();
        rowsA.Should().BeEquivalentTo(rowsB, opts => opts.WithStrictOrdering());
    }

    [Fact]
    public void G_N31_2_9_T9AssetGraphRowIdsAreDeterministic()
    {
        if (!ShouldRun()) return;
        var seedA = new T9DetectiveRainAlleySeedFactory().Create();
        var seedB = new T9DetectiveRainAlleySeedFactory().Create();
        var rowsA = seedA.BuildAssetGraph().Nodes.Select(n => n.Id).ToArray();
        var rowsB = seedB.BuildAssetGraph().Nodes.Select(n => n.Id).ToArray();
        rowsA.Should().BeEquivalentTo(rowsB, opts => opts.WithStrictOrdering());
    }

    [Fact]
    public void G_N31_2_10_T14AssetGraphRowIdsAreDeterministic()
    {
        if (!ShouldRun()) return;
        var seedA = new T14SciFiCorridorBreachSeedFactory().Create();
        var seedB = new T14SciFiCorridorBreachSeedFactory().Create();
        var rowsA = seedA.BuildAssetGraph().Nodes.Select(n => n.Id).ToArray();
        var rowsB = seedB.BuildAssetGraph().Nodes.Select(n => n.Id).ToArray();
        rowsA.Should().BeEquivalentTo(rowsB, opts => opts.WithStrictOrdering());
    }

    [Fact]
    public void G_N31_2_11_AllAssetRowIdsUniqueAcrossStories()
    {
        if (!ShouldRun()) return;
        var all = new[]
            {
                new T7KrishnaArjunaSeedFactory().Create().BuildAssetGraph().Nodes,
                new T8FishermanStormSeedFactory().Create().BuildAssetGraph().Nodes,
                new T9DetectiveRainAlleySeedFactory().Create().BuildAssetGraph().Nodes,
                new T14SciFiCorridorBreachSeedFactory().Create().BuildAssetGraph().Nodes,
            }
            .SelectMany(ns => ns.Select(n => n.Id))
            .ToArray();
        all.Distinct().Should().HaveCount(all.Length, "scope-segmented allocator must not collide across stories");
    }

    [Fact]
    public void G_N31_2_12_TrainingRowIdsDeterministicAcrossStories()
    {
        if (!ShouldRun()) return;
        var a7 = new T7KrishnaArjunaSeedFactory().Create().ColdStartTrainingExamples().Select(e => e.Id).ToArray();
        var b7 = new T7KrishnaArjunaSeedFactory().Create().ColdStartTrainingExamples().Select(e => e.Id).ToArray();
        a7.Should().BeEquivalentTo(b7, opts => opts.WithStrictOrdering());

        var a8 = new T8FishermanStormSeedFactory().Create().ColdStartTrainingExamples().Select(e => e.Id).ToArray();
        a7.Intersect(a8).Should().BeEmpty("scope-segmentation between t7 and t8 must hold");
    }

    [Fact]
    public void G_N31_2_13_FeedbackRowIdsDeterministicAcrossStories()
    {
        if (!ShouldRun()) return;
        var a = new T9DetectiveRainAlleySeedFactory().Create().LabFeedbackEvents().Select(e => e.Id).ToArray();
        var b = new T9DetectiveRainAlleySeedFactory().Create().LabFeedbackEvents().Select(e => e.Id).ToArray();
        a.Should().BeEquivalentTo(b, opts => opts.WithStrictOrdering());
    }

    [Fact]
    public void G_N31_2_14_SeedTreeContainsZeroGuidNewGuid()
    {
        if (!ShouldRun()) return;
        var seedDir = Path.Combine(RepoRoot(), "src", "SharedLibrary", "Intelligence", "Seed");
        var hits = Directory.EnumerateFiles(seedDir, "*.cs", SearchOption.AllDirectories)
            .SelectMany(f => File.ReadAllLines(f)
                .Select((line, idx) => new { f, idx, line })
                .Where(x => x.line.Contains("Guid.NewGuid", StringComparison.Ordinal)))
            .ToArray();
        hits.Should().BeEmpty(
            "Phase-V Cat-B determinism remediation: src/SharedLibrary/Intelligence/Seed/ must contain zero Guid.NewGuid() calls. " +
            "Found: " + string.Join("; ", hits.Select(h => $"{h.f}:{h.idx + 1}")));
    }
}
