// VL.cog.diff — Functional facts for RenderIRDiffComputer.
//
// Locks completeness, minimality, determinism, and end-to-end composition
// with EditBlastRadiusAnalyzer.

using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Contracts.VideoLab.V1;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Models.World;

namespace IntegrationTests;

public sealed class RenderIRDiffComputerTests
{
    // ─── Builders (small, readable, mutator-friendly) ────────────────────

    private static IReadOnlyDictionary<string, string> P(params (string k, string v)[] kv) =>
        kv.ToDictionary(p => p.k, p => p.v);

    private static RenderIR Ir(
        IReadOnlyList<RenderInput>?  inputs  = null,
        IReadOnlyList<RenderLayer>?  layers  = null,
        IReadOnlyList<RenderFilter>? filters = null,
        RenderAudioGraph?            audio   = null,
        RenderOutput?                output  = null) =>
        new(
            Version: "1.0",
            Inputs:  inputs  ?? new[] { new RenderInput("img1", "image", "/p/1.png", "h1") },
            Layers:  layers  ?? new[] { new RenderLayer(0, "img1", P()) },
            Filters: filters ?? System.Array.Empty<RenderFilter>(),
            Audio:   audio   ?? new RenderAudioGraph(System.Array.Empty<string>(), System.Array.Empty<string>(), null),
            Output:  output  ?? new RenderOutput(1920, 1080, 30, "h264", "mp4"));

    // ─── Degenerate cases ────────────────────────────────────────────────

    [Fact]
    public void Diff_BothNull_EmptyChangeList()
    {
        RenderIRDiffComputer.Diff(null, null).Should().BeEmpty();
    }

    [Fact]
    public void Diff_NullToConcrete_SingleOutputChange_ForcesGlobalBlast()
    {
        var changes = RenderIRDiffComputer.Diff(null, Ir());
        changes.Should().HaveCount(1);
        changes.Single().Kind.Should().Be(EditChangeKind.Output);
    }

    [Fact]
    public void Diff_ConcreteToNull_SingleOutputChange_ForcesGlobalBlast()
    {
        var changes = RenderIRDiffComputer.Diff(Ir(), null);
        changes.Should().HaveCount(1);
        changes.Single().Kind.Should().Be(EditChangeKind.Output);
    }

    [Fact]
    public void Diff_EqualIrs_EmptyChangeList()
    {
        // Round-trip: two structurally identical IRs produce zero changes.
        RenderIRDiffComputer.Diff(Ir(), Ir()).Should().BeEmpty();
    }

    // ─── Inputs ──────────────────────────────────────────────────────────

    [Fact]
    public void Diff_InputContentHashChanged_EmitsInputContentChange()
    {
        var before = Ir(inputs: new[] { new RenderInput("img1", "image", "/p/1.png", "h1") });
        var after  = Ir(inputs: new[] { new RenderInput("img1", "image", "/p/1.png", "h2") });

        var changes = RenderIRDiffComputer.Diff(before, after);
        changes.Should().ContainSingle();
        changes.Single().Kind.Should().Be(EditChangeKind.InputContent);
        changes.Single().Key.Should().Be("img1");
    }

    [Fact]
    public void Diff_InputPathChange_SameHash_NoChange_RenderEquivalent()
    {
        // Bytes identical → render output identical → no dirty signal.
        var before = Ir(inputs: new[] { new RenderInput("img1", "image", "/old/p.png", "h1") });
        var after  = Ir(inputs: new[] { new RenderInput("img1", "image", "/new/p.png", "h1") });

        RenderIRDiffComputer.Diff(before, after).Should().BeEmpty();
    }

    [Fact]
    public void Diff_InputAdded_EmitsInputContentForNewId()
    {
        var before = Ir(inputs: new[] { new RenderInput("img1", "image", "/p/1.png", "h1") });
        var after  = Ir(inputs: new[]
        {
            new RenderInput("img1", "image", "/p/1.png", "h1"),
            new RenderInput("img2", "image", "/p/2.png", "h2"),
        });

        var changes = RenderIRDiffComputer.Diff(before, after);
        changes.Should().ContainSingle();
        changes.Single().Should().Be(new EditChange(EditChangeKind.InputContent, "img2"));
    }

    [Fact]
    public void Diff_InputRemoved_EmitsInputContentForOldId()
    {
        var before = Ir(inputs: new[]
        {
            new RenderInput("img1", "image", "/p/1.png", "h1"),
            new RenderInput("img2", "image", "/p/2.png", "h2"),
        });
        var after  = Ir(inputs: new[] { new RenderInput("img1", "image", "/p/1.png", "h1") });

        var changes = RenderIRDiffComputer.Diff(before, after);
        changes.Should().ContainSingle();
        changes.Single().Should().Be(new EditChange(EditChangeKind.InputContent, "img2"));
    }

    [Fact]
    public void Diff_InputReorderedOnly_NoChange_SetSemantics()
    {
        // Operator dragged inputs around in the UI list — no render impact.
        var a = new RenderInput("a", "image", "/a.png", "ha");
        var b = new RenderInput("b", "image", "/b.png", "hb");
        var before = Ir(inputs: new[] { a, b });
        var after  = Ir(inputs: new[] { b, a });

        RenderIRDiffComputer.Diff(before, after).Should().BeEmpty();
    }

    // ─── Layers ──────────────────────────────────────────────────────────

    [Fact]
    public void Diff_LayerParamsChanged_EmitsLayerParamsForOrder()
    {
        var before = Ir(layers: new[] { new RenderLayer(0, "img1", P(("opacity", "1.0"))) });
        var after  = Ir(layers: new[] { new RenderLayer(0, "img1", P(("opacity", "0.5"))) });

        var changes = RenderIRDiffComputer.Diff(before, after);
        changes.Should().ContainSingle();
        changes.Single().Should().Be(new EditChange(EditChangeKind.LayerParams, "0"));
    }

    [Fact]
    public void Diff_LayerInputIdRebound_TreatedAsLayerParamsChange()
    {
        // Layer kept its Order but now points at a different input.
        // The blast-analyzer's dirty rule is keyed on Order, so emitting
        // LayerParams (not InputContent) is the right signal.
        var before = Ir(layers: new[] { new RenderLayer(0, "img1", P()) });
        var after  = Ir(layers: new[] { new RenderLayer(0, "img2", P()) },
                        inputs: new[]
                        {
                            new RenderInput("img1", "image", "/p/1.png", "h1"),
                            new RenderInput("img2", "image", "/p/2.png", "h2"),
                        });

        var changes = RenderIRDiffComputer.Diff(before, after);
        // We expect: 1 InputContent (img2 added) + 1 LayerParams (rebound).
        changes.Should().Contain(new EditChange(EditChangeKind.LayerParams, "0"));
        changes.Should().Contain(new EditChange(EditChangeKind.InputContent, "img2"));
    }

    [Fact]
    public void Diff_LayerAdded_EmitsLayerParams()
    {
        var before = Ir(layers: new[] { new RenderLayer(0, "img1", P()) });
        var after  = Ir(layers: new[]
        {
            new RenderLayer(0, "img1", P()),
            new RenderLayer(1, "img1", P()),
        });

        var changes = RenderIRDiffComputer.Diff(before, after);
        changes.Should().ContainSingle();
        changes.Single().Should().Be(new EditChange(EditChangeKind.LayerParams, "1"));
    }

    [Fact]
    public void Diff_LayerRemoved_EmitsLayerParams()
    {
        var before = Ir(layers: new[]
        {
            new RenderLayer(0, "img1", P()),
            new RenderLayer(1, "img1", P()),
        });
        var after  = Ir(layers: new[] { new RenderLayer(0, "img1", P()) });

        var changes = RenderIRDiffComputer.Diff(before, after);
        changes.Should().ContainSingle();
        changes.Single().Should().Be(new EditChange(EditChangeKind.LayerParams, "1"));
    }

    [Fact]
    public void Diff_LayersReorderedSameOrders_NoChange()
    {
        // Same layers (same Orders + same InputIds + same Params), just
        // reordered in the parallel list → no change.
        var l0 = new RenderLayer(0, "img1", P(("k", "v")));
        var l1 = new RenderLayer(1, "img1", P(("k", "v")));
        var before = Ir(layers: new[] { l0, l1 });
        var after  = Ir(layers: new[] { l1, l0 });

        RenderIRDiffComputer.Diff(before, after).Should().BeEmpty();
    }

    // ─── Filters ─────────────────────────────────────────────────────────

    [Fact]
    public void Diff_FilterParamsChanged_EmitsFilterParamsForName()
    {
        var before = Ir(filters: new[] { new RenderFilter("vignette", P(("strength", "0.4"))) });
        var after  = Ir(filters: new[] { new RenderFilter("vignette", P(("strength", "0.7"))) });

        var changes = RenderIRDiffComputer.Diff(before, after);
        changes.Should().ContainSingle();
        changes.Single().Should().Be(new EditChange(EditChangeKind.FilterParams, "vignette"));
    }

    [Fact]
    public void Diff_FilterAddedAndRemoved_EmitsBothByName()
    {
        var before = Ir(filters: new[] { new RenderFilter("old", P()) });
        var after  = Ir(filters: new[] { new RenderFilter("new", P()) });

        var changes = RenderIRDiffComputer.Diff(before, after);
        changes.Should().HaveCount(2);
        changes.Should().Contain(new EditChange(EditChangeKind.FilterParams, "old"));
        changes.Should().Contain(new EditChange(EditChangeKind.FilterParams, "new"));
    }

    // ─── Audio (single global signal) ────────────────────────────────────

    [Fact]
    public void Diff_AudioMusicChanged_EmitsSingleAudioGraphChange()
    {
        var before = Ir(audio: new RenderAudioGraph(System.Array.Empty<string>(), System.Array.Empty<string>(), "music-a"));
        var after  = Ir(audio: new RenderAudioGraph(System.Array.Empty<string>(), System.Array.Empty<string>(), "music-b"));

        var changes = RenderIRDiffComputer.Diff(before, after);
        changes.Should().ContainSingle();
        changes.Single().Should().Be(new EditChange(EditChangeKind.AudioGraph, ""));
    }

    [Fact]
    public void Diff_AudioVoiceListReorderedOnly_NoChange_SetSemantics()
    {
        var before = Ir(audio: new RenderAudioGraph(new[] { "v1", "v2" }, System.Array.Empty<string>(), null));
        var after  = Ir(audio: new RenderAudioGraph(new[] { "v2", "v1" }, System.Array.Empty<string>(), null));

        RenderIRDiffComputer.Diff(before, after).Should().BeEmpty();
    }

    [Fact]
    public void Diff_AudioVoiceAdded_EmitsSingleAudioGraphChange()
    {
        var before = Ir(audio: new RenderAudioGraph(new[] { "v1" }, System.Array.Empty<string>(), null));
        var after  = Ir(audio: new RenderAudioGraph(new[] { "v1", "v2" }, System.Array.Empty<string>(), null));

        var changes = RenderIRDiffComputer.Diff(before, after);
        changes.Should().ContainSingle();
        changes.Single().Kind.Should().Be(EditChangeKind.AudioGraph);
    }

    // ─── Output ──────────────────────────────────────────────────────────

    [Fact]
    public void Diff_OutputResolutionChanged_EmitsSingleOutputChange()
    {
        var before = Ir(output: new RenderOutput(1920, 1080, 30, "h264", "mp4"));
        var after  = Ir(output: new RenderOutput(3840, 2160, 30, "h264", "mp4"));

        var changes = RenderIRDiffComputer.Diff(before, after);
        changes.Should().ContainSingle();
        changes.Single().Should().Be(new EditChange(EditChangeKind.Output, ""));
    }

    [Fact]
    public void Diff_OutputCodecChanged_EmitsSingleOutputChange()
    {
        var before = Ir(output: new RenderOutput(1920, 1080, 30, "h264", "mp4"));
        var after  = Ir(output: new RenderOutput(1920, 1080, 30, "hevc", "mp4"));

        var changes = RenderIRDiffComputer.Diff(before, after);
        changes.Should().ContainSingle();
        changes.Single().Kind.Should().Be(EditChangeKind.Output);
    }

    // ─── Multi-change + ordering + determinism ──────────────────────────

    [Fact]
    public void Diff_MultipleConcurrentChanges_AllEmittedInDeterministicOrder()
    {
        var before = Ir(
            inputs:  new[] { new RenderInput("img1", "image", "/p/1.png", "h1") },
            layers:  new[] { new RenderLayer(0, "img1", P(("o", "1"))) },
            filters: new[] { new RenderFilter("vig", P(("s", "0.4"))) });
        var after = Ir(
            inputs:  new[] { new RenderInput("img1", "image", "/p/1.png", "h2") },           // hash change
            layers:  new[] { new RenderLayer(0, "img1", P(("o", "0.5"))) },                  // params change
            filters: new[] { new RenderFilter("vig", P(("s", "0.7"))) },                     // params change
            output:  new RenderOutput(3840, 2160, 30, "h264", "mp4"));                       // output change

        var changes = RenderIRDiffComputer.Diff(before, after);

        changes.Should().HaveCount(4);
        changes.Select(c => c.Kind).Should().Equal(
            EditChangeKind.InputContent, EditChangeKind.LayerParams,
            EditChangeKind.FilterParams, EditChangeKind.Output);
    }

    [Fact]
    public void Diff_Determinism_RepeatedCallsByteIdentical()
    {
        var before = Ir();
        var after  = Ir(inputs: new[] { new RenderInput("img1", "image", "/p/1.png", "h2") });

        var a = RenderIRDiffComputer.Diff(before, after);
        var b = RenderIRDiffComputer.Diff(before, after);
        a.Should().Equal(b);
    }

    // ─── End-to-end composition ──────────────────────────────────────────

    [Fact]
    public void DiffAndAnalyze_FullChain_ProducesBlastRadius()
    {
        // The capstone for this milestone: caller hands two IRs + the segment
        // set for `after` and gets back a fully-populated EditBlastRadius
        // ready to feed into JobEtaInput.BlastRadius.
        var before = Ir(layers: new[] { new RenderLayer(0, "img1", P(("opacity", "1.0"))) });
        var after  = Ir(layers: new[] { new RenderLayer(0, "img1", P(("opacity", "0.5"))) });

        var afterSet = new IrSegmentSet(
            JobId:           System.Guid.NewGuid(),
            SnapshotId:      System.Guid.NewGuid(),
            IrVersion:       "1.0",
            TotalDurationMs: 6_000,
            Segments: new[]
            {
                new IrSegment(1, 0,    3_000, "h-seg-1", new[] { "img1" }, new[] { 0 }, System.Array.Empty<string>()),
                new IrSegment(2, 3_000, 6_000, "h-seg-2", new[] { "img1" }, new[] { 0 }, System.Array.Empty<string>()),
            },
            SegmentedAtUtc: System.DateTime.UtcNow);

        var radius = RenderIRDiffComputer.DiffAndAnalyze(before, after, afterSet);

        radius.Should().NotBeNull();
        radius.AppliedChanges.Should().ContainSingle();
        radius.AppliedChanges.Single().Kind.Should().Be(EditChangeKind.LayerParams);
        radius.IsGlobalBlast.Should().BeFalse();
        radius.DirtySegmentCount.Should().Be(2, "both segments reference layer order 0");
    }

    [Fact]
    public void DiffAndAnalyze_AudioChange_ProducesGlobalBlast()
    {
        // Audio = global per the analyzer's two-phase rule. The diff produces
        // exactly one AudioGraph change, the analyzer fans it out to every
        // segment regardless of segment-layer references.
        var before = Ir(audio: new RenderAudioGraph(System.Array.Empty<string>(), System.Array.Empty<string>(), "m-a"));
        var after  = Ir(audio: new RenderAudioGraph(System.Array.Empty<string>(), System.Array.Empty<string>(), "m-b"));

        var afterSet = new IrSegmentSet(
            JobId: System.Guid.NewGuid(), SnapshotId: System.Guid.NewGuid(),
            IrVersion: "1.0", TotalDurationMs: 9_000,
            Segments: new[]
            {
                new IrSegment(1, 0,     3_000, "h1", new[] { "img1" }, new[] { 0 }, System.Array.Empty<string>()),
                new IrSegment(2, 3_000, 6_000, "h2", new[] { "img1" }, new[] { 0 }, System.Array.Empty<string>()),
                new IrSegment(3, 6_000, 9_000, "h3", new[] { "img1" }, new[] { 0 }, System.Array.Empty<string>()),
            },
            SegmentedAtUtc: System.DateTime.UtcNow);

        var radius = RenderIRDiffComputer.DiffAndAnalyze(before, after, afterSet);

        radius.IsGlobalBlast.Should().BeTrue();
        radius.DirtySegmentCount.Should().Be(3);
        radius.AppliedChanges.Single().Kind.Should().Be(EditChangeKind.AudioGraph);
    }

    [Fact]
    public void DiffAndAnalyze_NoChanges_BlastRadiusIsNoOp_ShortCircuits()
    {
        // Locks the operator-feedback short-circuit: equal IRs → IsNoOp.
        // Combined with EtaCalculator: NoOp blast → render cost = 0.
        var ir = Ir();
        var afterSet = new IrSegmentSet(
            JobId: System.Guid.NewGuid(), SnapshotId: System.Guid.NewGuid(),
            IrVersion: "1.0", TotalDurationMs: 3_000,
            Segments: new[] { new IrSegment(1, 0, 3_000, "h", new[] { "img1" }, new[] { 0 }, System.Array.Empty<string>()) },
            SegmentedAtUtc: System.DateTime.UtcNow);

        var radius = RenderIRDiffComputer.DiffAndAnalyze(ir, ir, afterSet);

        radius.IsNoOp.Should().BeTrue();
        radius.DirtySegmentCount.Should().Be(0);
        radius.EstimatedExtraRenderMs.Should().Be(0);
    }
}
