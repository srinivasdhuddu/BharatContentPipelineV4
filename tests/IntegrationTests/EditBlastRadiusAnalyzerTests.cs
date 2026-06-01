// VL.cog.blast — Functional facts for EditBlastRadiusAnalyzer.
//
// Locks the predictive cognitive surface that powers the operator's
// "what will this edit cost?" inline preview.

using FluentAssertions;
using SharedLibrary.Contracts.VideoLab.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class EditBlastRadiusAnalyzerTests
{
    // ─── Helpers ─────────────────────────────────────────────────────────
    //
    // A 5-segment timeline used by most facts:
    //   Seg 0 [   0..  3s]  inputs:[a]      layers:[0]    filters:[]
    //   Seg 1 [3000..  6s]  inputs:[a,b]    layers:[1,2]  filters:[blur]
    //   Seg 2 [6000..  9s]  inputs:[c]      layers:[3]    filters:[blur,vignette]
    //   Seg 3 [9000.. 12s]  inputs:[d]      layers:[4]    filters:[]
    //   Seg 4 [12000..15s]  inputs:[e]      layers:[5]    filters:[grade]
    //
    // SceneNumbers are 10..14 (deliberately non-contiguous-with-zero so we
    // catch any code that confuses index with scene-number).
    private static IrSegmentSet FiveSegmentSet() => new(
        JobId:           Guid.NewGuid(),
        SnapshotId:      Guid.NewGuid(),
        IrVersion:       "1.0",
        TotalDurationMs: 15_000,
        Segments: new[]
        {
            new IrSegment(10,    0,  3_000, new string('0', 64),
                InputIds: new[] { "a" }, LayerOrders: new[] { 0 }, FilterNames: Array.Empty<string>()),
            new IrSegment(11, 3_000, 6_000, new string('1', 64),
                InputIds: new[] { "a", "b" }, LayerOrders: new[] { 1, 2 }, FilterNames: new[] { "blur" }),
            new IrSegment(12, 6_000, 9_000, new string('2', 64),
                InputIds: new[] { "c" }, LayerOrders: new[] { 3 }, FilterNames: new[] { "blur", "vignette" }),
            new IrSegment(13, 9_000, 12_000, new string('3', 64),
                InputIds: new[] { "d" }, LayerOrders: new[] { 4 }, FilterNames: Array.Empty<string>()),
            new IrSegment(14, 12_000, 15_000, new string('4', 64),
                InputIds: new[] { "e" }, LayerOrders: new[] { 5 }, FilterNames: new[] { "grade" }),
        },
        SegmentedAtUtc: DateTime.UtcNow);

    // ─── Facts ───────────────────────────────────────────────────────────

    [Fact]
    public void NoChanges_YieldsZeroDirty_AndIsNoOp()
    {
        var radius = EditBlastRadiusAnalyzer.Analyze(FiveSegmentSet(), Array.Empty<EditChange>());

        radius.IsNoOp.Should().BeTrue();
        radius.DirtySegmentCount.Should().Be(0);
        radius.IsGlobalBlast.Should().BeFalse();
        radius.EstimatedExtraRenderMs.Should().Be(0);
        radius.FirstDirtyStartMs.Should().Be(0);
        radius.LastDirtyEndMs.Should().Be(0);
    }

    [Fact]
    public void InputContentChange_DirtiesOnlySegmentsReferencingThatInput()
    {
        // Input "a" is referenced by segments 0 and 1 only. Segments 2/3/4
        // must stay clean. This is the headline cache-reuse invariant —
        // without it every input swap would dirty the whole timeline.
        var radius = EditBlastRadiusAnalyzer.Analyze(
            FiveSegmentSet(),
            new[] { new EditChange(EditChangeKind.InputContent, "a") });

        radius.DirtySegmentIndices.Should().Equal(0, 1);
        radius.DirtySceneNumbers.Should().Equal(10, 11);
        radius.IsGlobalBlast.Should().BeFalse();
        radius.DirtyFraction.Should().BeApproximately(2.0 / 5.0, 1e-9);
    }

    [Fact]
    public void LayerParamsChange_DirtiesOnlySegmentContainingThatLayerOrder()
    {
        // Layer order 3 lives only in segment 2.
        var radius = EditBlastRadiusAnalyzer.Analyze(
            FiveSegmentSet(),
            new[] { new EditChange(EditChangeKind.LayerParams, "3") });

        radius.DirtySegmentIndices.Should().Equal(2);
        radius.DirtySceneNumbers.Should().Equal(12);
        radius.FirstDirtyStartMs.Should().Be(6_000);
        radius.LastDirtyEndMs.Should().Be(9_000);
    }

    [Fact]
    public void FilterParamsChange_DirtiesEverySegmentContainingThatFilter()
    {
        // Filter "blur" lives in segments 1 and 2.
        var radius = EditBlastRadiusAnalyzer.Analyze(
            FiveSegmentSet(),
            new[] { new EditChange(EditChangeKind.FilterParams, "blur") });

        radius.DirtySegmentIndices.Should().Equal(1, 2);
        radius.FirstDirtyStartMs.Should().Be(3_000);
        radius.LastDirtyEndMs.Should().Be(9_000);
    }

    [Fact]
    public void AudioGraphChange_TriggersGlobalBlast_AllSegmentsDirty()
    {
        // Audio is a global timeline (per spec §3.7 lanes 8/9/10) — any
        // mutation dirties every segment regardless of which inputs it touches.
        var radius = EditBlastRadiusAnalyzer.Analyze(
            FiveSegmentSet(),
            new[] { new EditChange(EditChangeKind.AudioGraph, "") });

        radius.IsGlobalBlast.Should().BeTrue();
        radius.DirtySegmentCount.Should().Be(5);
        radius.DirtyFraction.Should().Be(1.0);
        radius.FirstDirtyStartMs.Should().Be(0);
        radius.LastDirtyEndMs.Should().Be(15_000);
    }

    [Fact]
    public void OutputChange_TriggersGlobalBlast_AllSegmentsDirty()
    {
        // Codec/dims/fps changes invalidate every cached MP4.
        var radius = EditBlastRadiusAnalyzer.Analyze(
            FiveSegmentSet(),
            new[] { new EditChange(EditChangeKind.Output, "") });

        radius.IsGlobalBlast.Should().BeTrue();
        radius.DirtySegmentCount.Should().Be(5);
    }

    [Fact]
    public void MultipleChanges_AccumulateAsUnion_OfDirtySets()
    {
        // Input "c" → segment 2; Layer order 4 → segment 3. Union = {2, 3}.
        var radius = EditBlastRadiusAnalyzer.Analyze(
            FiveSegmentSet(),
            new[]
            {
                new EditChange(EditChangeKind.InputContent, "c"),
                new EditChange(EditChangeKind.LayerParams, "4"),
            });

        radius.DirtySegmentIndices.Should().Equal(2, 3);
        radius.IsGlobalBlast.Should().BeFalse();
    }

    [Fact]
    public void GlobalBlastChange_OverridesLocalChanges_StillIsGlobalBlast()
    {
        // Even with one local change, an audio change forces global blast.
        var radius = EditBlastRadiusAnalyzer.Analyze(
            FiveSegmentSet(),
            new[]
            {
                new EditChange(EditChangeKind.InputContent, "a"),  // would be local
                new EditChange(EditChangeKind.AudioGraph,  ""),    // forces global
            });

        radius.IsGlobalBlast.Should().BeTrue();
        radius.DirtySegmentCount.Should().Be(5);
    }

    [Fact]
    public void EstimatedExtraRenderMs_Equals_DirtyCount_TimesAvgPerSegment()
    {
        // Defaults to HeuristicIncrementalRenderer.AvgRenderMsPerSegment (5_000).
        // Locks the prediction-equals-eventual-plan-cost contract: when the
        // operator commits, HeuristicIncrementalRenderer.PlanAsync produces
        // the same EstimatedWallTimeMs as the predictive blast radius.
        var radius = EditBlastRadiusAnalyzer.Analyze(
            FiveSegmentSet(),
            new[] { new EditChange(EditChangeKind.InputContent, "a") });   // dirties 2

        radius.EstimatedExtraRenderMs.Should().Be(2 * EditBlastRadiusAnalyzer.DefaultAvgRenderMsPerSegment);
    }

    [Fact]
    public void EstimatedExtraRenderMs_HonoursCustomBudget()
    {
        // Faster machines or different codecs → caller passes a different budget.
        var radius = EditBlastRadiusAnalyzer.Analyze(
            FiveSegmentSet(),
            new[] { new EditChange(EditChangeKind.AudioGraph, "") },       // global → 5 dirty
            avgRenderMsPerSegment: 1_200);

        radius.EstimatedExtraRenderMs.Should().Be(5 * 1_200);
    }

    [Fact]
    public void UnknownInputId_DirtiesNothing_NotAGlobalBlast()
    {
        // Defensive: caller may stage a change against an input the segment
        // set doesn't yet know about (race between IR refresh + edit). We
        // treat it as a no-op rather than over-dirty defensively.
        var radius = EditBlastRadiusAnalyzer.Analyze(
            FiveSegmentSet(),
            new[] { new EditChange(EditChangeKind.InputContent, "ghost") });

        radius.IsNoOp.Should().BeTrue();
        radius.IsGlobalBlast.Should().BeFalse();
    }

    [Fact]
    public void UnparseableLayerOrder_IsSilentlyIgnored_NoThrow()
    {
        // The Key for LayerParams should be a numeric Order. Garbage strings
        // (UI bug, stale event) must not crash the analyzer — silently dropped.
        var radius = EditBlastRadiusAnalyzer.Analyze(
            FiveSegmentSet(),
            new[] { new EditChange(EditChangeKind.LayerParams, "not-a-number") });

        radius.IsNoOp.Should().BeTrue();
    }

    [Fact]
    public void EmptySegmentSet_ReturnsZeroRadius_WithEmptyDirtyLists_NoThrow()
    {
        // A freshly created job with no scenes yet — analyzer must still
        // return a sensible shape so the UI can bind without null-checks.
        var empty = new IrSegmentSet(
            Guid.NewGuid(), Guid.NewGuid(), "1.0", 0,
            Array.Empty<IrSegment>(), DateTime.UtcNow);

        var radius = EditBlastRadiusAnalyzer.Analyze(
            empty,
            new[] { new EditChange(EditChangeKind.AudioGraph, "") });

        radius.TotalSegmentCount.Should().Be(0);
        radius.DirtySegmentCount.Should().Be(0);
        radius.IsGlobalBlast.Should().BeFalse("no segments to dirty even on global change");
        radius.DirtyFraction.Should().Be(0);
    }

    [Fact]
    public void Determinism_RepeatedAnalysisProducesIdenticalRadius()
    {
        // The radius is fed back into the operator UI on every keystroke —
        // jitter would cause flicker. Locks pure-function determinism.
        var changes = new[]
        {
            new EditChange(EditChangeKind.InputContent, "a"),
            new EditChange(EditChangeKind.FilterParams, "blur"),
        };
        var r1 = EditBlastRadiusAnalyzer.Analyze(FiveSegmentSet(), changes);
        var r2 = EditBlastRadiusAnalyzer.Analyze(FiveSegmentSet(), changes);

        r2.DirtySegmentIndices.Should().Equal(r1.DirtySegmentIndices);
        r2.EstimatedExtraRenderMs.Should().Be(r1.EstimatedExtraRenderMs);
        r2.FirstDirtyStartMs.Should().Be(r1.FirstDirtyStartMs);
        r2.LastDirtyEndMs.Should().Be(r1.LastDirtyEndMs);
    }

    [Fact]
    public void BlastSpan_ReportsEarliestStart_AndLatestEnd_AcrossDirtySegments()
    {
        // Useful for UI: highlight a continuous "affected timeline" band even
        // if the dirty segments are non-contiguous (e.g. seg 0 and seg 4).
        var radius = EditBlastRadiusAnalyzer.Analyze(
            FiveSegmentSet(),
            new[]
            {
                new EditChange(EditChangeKind.LayerParams, "0"),  // seg 0 → [0..3000]
                new EditChange(EditChangeKind.LayerParams, "5"),  // seg 4 → [12000..15000]
            });

        radius.DirtySegmentIndices.Should().Equal(0, 4);
        radius.FirstDirtyStartMs.Should().Be(0);
        radius.LastDirtyEndMs.Should().Be(15_000);
    }
}
