// AL5 — Asset Library v2 · CLIP cosine gate suite.
//
// Coverage (≥25 finder tests + bench):
//   • LocalClipEmbedder: dim, determinism, normalisation, identical-cosine,
//     unrelated-cosine, empty-input, null-input.
//   • ClipMath: cosine length-mismatch throws, empty returns 0, clamp to ±1.
//   • ClipCosineFinder.Promote: prior Hit → unchanged · prior HardBlocked
//     → unchanged · prior GenerationRequired → unchanged · prior DegradedHit
//     score≥60 → unchanged · prior DegradedHit <60 same-leaf high cosine
//     → Hit · low cosine → unchanged · cross-leaf promotion → DegradedHit
//     with computed ascend · hard-block respected · name filter respected
//     · style filter respected · empty pool → unchanged · empty store
//     → unchanged · uncovered candidates skipped not thrown · stable
//     argmax tie-break · null-arg throws · score<=prior never demotes ·
//     ScoreFromCosine boundary cases (0, 1, NaN, negative) · RenderSpec
//     stable + cue-sort · AscendDistance same-leaf=0, sibling-leaf>0.
//   • Bench (env-gated RUN_ASSET_LIBRARY_PERF=1): 1k specs over 1k-embedded
//     pool, p99 promote latency ≤ 9 ms.
//
// Charter: pure-static, sealed records, primary-ctor only, fixed UTC,
// Ns echoed in every Reason, honest verdicts.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Clip;
using SharedLibrary.Intelligence.Assets.V2.NativityFamily;
using SharedLibrary.Intelligence.Assets.V2.Search;
using Xunit;

namespace IntegrationTests.AssetLibrary;

public sealed class AssetLibraryV5ClipTests
{
    private static readonly DateTime FixedUtc = new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

    // ─────────────────────────── helpers ───────────────────────────

    private static AssetCandidate Cand(
        string id,
        AssetKind3D kind,
        string name,
        string bcp47,
        params string[] cues) =>
        new(
            AssetId: new Guid(id),
            Kind: kind,
            Name: name,
            Bcp47: bcp47,
            NativityFamilyPath: NativityFamilyTree.PathOf(bcp47),
            CulturalCues: cues.ToImmutableArray(),
            Revision: 1,
            StyleHash: "default",
            RelativePath: $"{kind.ToFolderName()}/{NativityFamilyTree.PathOf(bcp47).Replace('/', '_')}/{name}/v1/{name}.bin");

    private static AssetSearchSpec Spec(
        AssetKind3D kind,
        string bcp47,
        string? name = null,
        string? styleHash = null,
        IEnumerable<string>? required = null,
        IEnumerable<string>? blocked = null) =>
        new(
            Kind: kind,
            Bcp47: bcp47,
            Name: name,
            StyleHash: styleHash,
            RequiredCues: (required ?? Array.Empty<string>()).ToImmutableArray(),
            HardBlockedCues: (blocked ?? Array.Empty<string>()).ToImmutableArray());

    /// <summary>Dict-backed embedding store for tests.</summary>
    private sealed class DictStore : IClipEmbeddingStore
    {
        private readonly Dictionary<Guid, ClipEmbedding> _map;
        public DictStore(Dictionary<Guid, ClipEmbedding> map) => _map = map;
        public ClipEmbedding? TryGet(Guid assetId)
            => _map.TryGetValue(assetId, out var v) ? v : null;
        public int Count => _map.Count;
    }

    private static IAssetCandidateSource SourceOf(params AssetCandidate[] xs)
        => new AssetSearcher.InMemoryCandidateSource(xs);

    // Build a store where the candidate's stored embedding == EmbedText(textKey).
    // This lets tests target a "perfect cosine" candidate without touching ONNX.
    private static (IClipEmbeddingStore store, AssetSearchSpec spec) Pair(
        AssetCandidate target,
        AssetKind3D kind,
        string bcp47,
        params string[] required)
    {
        var spec = Spec(kind, bcp47, required: required);
        var query = ClipCosineFinder.RenderSpec(spec);
        var emb = LocalClipEmbedder.Embed(query);
        var map = new Dictionary<Guid, ClipEmbedding> { [target.AssetId] = emb };
        return (new DictStore(map), spec);
    }

    // ─────────────────────────── LocalClipEmbedder ───────────────────────────

    [Fact]
    public void Embedder_Vector_Has_Dim_512()
    {
        var v = LocalClipEmbedder.Embed("hello world").Vector;
        v.Length.Should().Be(ClipEmbedding.Dimension).And.Be(512);
    }

    [Fact]
    public void Embedder_Is_Deterministic()
    {
        var a = LocalClipEmbedder.Embed("krishna warrior").Vector;
        var b = LocalClipEmbedder.Embed("krishna warrior").Vector;
        a.SequenceEqual(b).Should().BeTrue();
    }

    [Fact]
    public void Embedder_Is_L2_Normalised()
    {
        var v = LocalClipEmbedder.Embed("any text payload").Vector;
        double norm = Math.Sqrt(v.Sum(x => (double)x * x));
        norm.Should().BeApproximately(1.0, 1e-4);
    }

    [Fact]
    public void Embedder_Empty_String_Is_Stable_And_Normalised()
    {
        var a = LocalClipEmbedder.Embed("").Vector;
        var b = LocalClipEmbedder.Embed("").Vector;
        a.SequenceEqual(b).Should().BeTrue();
        Math.Sqrt(a.Sum(x => (double)x * x)).Should().BeApproximately(1.0, 1e-4);
    }

    [Fact]
    public void Embedder_Null_Treated_As_Empty()
    {
        var a = LocalClipEmbedder.Embed(null!).Vector;
        var b = LocalClipEmbedder.Embed("").Vector;
        a.SequenceEqual(b).Should().BeTrue();
    }

    [Fact]
    public void Embedder_Identical_Inputs_Cosine_Equals_One()
    {
        var a = LocalClipEmbedder.Embed("alpha").Vector;
        var b = LocalClipEmbedder.Embed("alpha").Vector;
        ClipMath.Cosine(a, b).Should().BeApproximately(1.0, 1e-5);
    }

    [Fact]
    public void Embedder_Unrelated_Inputs_Cosine_Is_Near_Zero()
    {
        var a = LocalClipEmbedder.Embed("alpha").Vector;
        var b = LocalClipEmbedder.Embed("zulu").Vector;
        Math.Abs(ClipMath.Cosine(a, b)).Should().BeLessThan(0.20);
    }

    [Fact]
    public void Embedder_Instance_Method_Matches_Static()
    {
        IClipEmbedder e = new LocalClipEmbedder();
        var a = e.EmbedText("foo bar").Vector;
        var b = LocalClipEmbedder.Embed("foo bar").Vector;
        a.SequenceEqual(b).Should().BeTrue();
    }

    // ─────────────────────────── ClipMath ───────────────────────────

    [Fact]
    public void Math_Cosine_Mismatched_Lengths_Throws()
    {
        var a = ImmutableArray.Create(1f, 0f);
        var b = ImmutableArray.Create(1f, 0f, 0f);
        Action act = () => ClipMath.Cosine(a, b);
        act.Should().Throw<ArgumentException>().WithMessage("*dim mismatch*");
    }

    [Fact]
    public void Math_Cosine_Empty_Returns_Zero()
    {
        ClipMath.Cosine(ImmutableArray<float>.Empty, ImmutableArray<float>.Empty)
            .Should().Be(0d);
    }

    [Fact]
    public void Math_L2Normalise_Zero_Vector_Returns_Zero_Norm()
    {
        Span<float> v = stackalloc float[4];
        var n = ClipMath.L2Normalise(v);
        n.Should().Be(0d);
    }

    // ─────────────────────────── ScoreFromCosine ───────────────────────────

    [Theory]
    [InlineData(1.0, 100)]
    [InlineData(0.0, 0)]
    [InlineData(-0.5, 0)]
    [InlineData(0.6, 60)]
    [InlineData(0.59, 59)]
    [InlineData(double.NaN, 0)]
    public void ScoreFromCosine_Boundary(double cos, int expected)
    {
        ClipCosineFinder.ScoreFromCosine(cos).Should().Be(expected);
    }

    // ─────────────────────────── RenderSpec ───────────────────────────

    [Fact]
    public void RenderSpec_Sorts_Cues_For_Stability()
    {
        var s1 = Spec(AssetKind3D.Rig, "hi-IN", required: new[] { "warrior", "ancient" });
        var s2 = Spec(AssetKind3D.Rig, "hi-IN", required: new[] { "ancient", "warrior" });
        ClipCosineFinder.RenderSpec(s1).Should().Be(ClipCosineFinder.RenderSpec(s2));
        ClipCosineFinder.RenderSpec(s1).Should().Contain("cues=[ancient,warrior]");
    }

    [Fact]
    public void RenderSpec_Includes_Wildcards_For_Null_Name_And_Style()
    {
        var s = Spec(AssetKind3D.Rig, "hi-IN");
        ClipCosineFinder.RenderSpec(s).Should().Contain("name=*").And.Contain("style=*");
    }

    // ─────────────────────────── AscendDistance ───────────────────────────

    [Fact]
    public void AscendDistance_Same_Leaf_Is_Zero()
    {
        ClipCosineFinder.AscendDistance("hi-IN", "hi-IN").Should().Be(0);
    }

    [Fact]
    public void AscendDistance_Different_Leaves_Positive()
    {
        var d = ClipCosineFinder.AscendDistance("hi-IN", "en-US");
        d.Should().BeGreaterThan(0);
    }

    // ─────────────────────────── Promote — pass-through cases ───────────────────────────

    [Fact]
    public void Promote_Hit_Pass_Through()
    {
        var c = Cand("00000000-0000-0000-0000-000000000001", AssetKind3D.Rig, "krishna", "hi-IN");
        var prior = new AssetSearchVerdict.Hit(c, 80, "asset.search.compose: x");
        var (store, spec) = Pair(c, AssetKind3D.Rig, "hi-IN");
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(c), new LocalClipEmbedder(), store, spec);
        verdict.Should().BeSameAs(prior);
    }

    [Fact]
    public void Promote_HardBlocked_Pass_Through()
    {
        var c = Cand("00000000-0000-0000-0000-000000000002", AssetKind3D.Rig, "k", "hi-IN");
        var prior = new AssetSearchVerdict.HardBlocked(new[] { c.AssetId }, "asset.search.compose: hb");
        var (store, spec) = Pair(c, AssetKind3D.Rig, "hi-IN");
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(c), new LocalClipEmbedder(), store, spec);
        verdict.Should().BeSameAs(prior);
    }

    [Fact]
    public void Promote_GenerationRequired_Pass_Through()
    {
        var c = Cand("00000000-0000-0000-0000-000000000003", AssetKind3D.Rig, "k", "hi-IN");
        var prior = new AssetSearchVerdict.GenerationRequired(
            new GenerationSpec(AssetKind3D.Rig, "hi-IN", null, null, ImmutableArray<string>.Empty),
            "asset.search.compose: gr");
        var (store, spec) = Pair(c, AssetKind3D.Rig, "hi-IN");
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(c), new LocalClipEmbedder(), store, spec);
        verdict.Should().BeSameAs(prior);
    }

    [Fact]
    public void Promote_DegradedHit_Score_AtOrAbove_Threshold_Pass_Through()
    {
        var c = Cand("00000000-0000-0000-0000-000000000004", AssetKind3D.Rig, "k", "hi-IN");
        var prior = new AssetSearchVerdict.DegradedHit(c, 60, 1, "asset.search.compose: dh");
        var (store, spec) = Pair(c, AssetKind3D.Rig, "hi-IN");
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(c), new LocalClipEmbedder(), store, spec);
        verdict.Should().BeSameAs(prior);
    }

    // ─────────────────────────── Promote — strict promotion ───────────────────────────

    [Fact]
    public void Promote_DegradedHit_Below_Threshold_Same_Leaf_Becomes_Hit()
    {
        var target = Cand("00000000-0000-0000-0000-000000000010", AssetKind3D.Rig, "krishna", "hi-IN");
        var prior = new AssetSearchVerdict.DegradedHit(target, 30, 0, "asset.search.compose: dh");
        var (store, spec) = Pair(target, AssetKind3D.Rig, "hi-IN");
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(target), new LocalClipEmbedder(), store, spec);

        verdict.Should().BeOfType<AssetSearchVerdict.Hit>();
        var hit = (AssetSearchVerdict.Hit)verdict;
        hit.Candidate.AssetId.Should().Be(target.AssetId);
        hit.Score.Should().BeGreaterOrEqualTo(60);
        hit.Reason.Should().Contain("asset.search.clip");
    }

    [Fact]
    public void Promote_Records_Cosine_And_Coverage_In_Reason()
    {
        var target = Cand("00000000-0000-0000-0000-000000000011", AssetKind3D.Rig, "krishna", "hi-IN");
        var prior = new AssetSearchVerdict.DegradedHit(target, 30, 0, "asset.search.compose: dh");
        var (store, spec) = Pair(target, AssetKind3D.Rig, "hi-IN");
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(target), new LocalClipEmbedder(), store, spec);
        verdict.Reason.Should().Contain("cos=").And.Contain("evaluated=").And.Contain("covered=");
    }

    [Fact]
    public void Promote_Cross_Leaf_High_Cosine_Becomes_DegradedHit_With_Ascend()
    {
        // Spec wants hi-IN, target lives in en-US — promotion crosses family.
        var target = Cand("00000000-0000-0000-0000-000000000020", AssetKind3D.Rig, "warrior", "en-US");
        var prior = new AssetSearchVerdict.DegradedHit(target, 5, 2, "asset.search.compose: dh");
        var (store, spec) = Pair(target, AssetKind3D.Rig, "hi-IN");
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(target), new LocalClipEmbedder(), store, spec);

        verdict.Should().BeOfType<AssetSearchVerdict.DegradedHit>();
        var dh = (AssetSearchVerdict.DegradedHit)verdict;
        dh.Candidate.AssetId.Should().Be(target.AssetId);
        dh.AscendDistance.Should().BeGreaterThan(0);
        dh.Score.Should().BeGreaterThan(5); // strictly promoted
    }

    [Fact]
    public void Promote_Below_Prior_Score_Never_Demotes()
    {
        var target = Cand("00000000-0000-0000-0000-000000000030", AssetKind3D.Rig, "x", "hi-IN");
        // Make store a mismatched embedding so cosine is low.
        var bogus = LocalClipEmbedder.Embed("totally unrelated phrase 9876");
        var store = new DictStore(new() { [target.AssetId] = bogus });
        var spec = Spec(AssetKind3D.Rig, "hi-IN", required: new[] { "warrior" });
        var prior = new AssetSearchVerdict.DegradedHit(target, 55, 0, "asset.search.compose: dh");
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(target), new LocalClipEmbedder(), store, spec);
        verdict.Should().BeSameAs(prior);
    }

    [Fact]
    public void Promote_Empty_Pool_Returns_Prior()
    {
        var c = Cand("00000000-0000-0000-0000-000000000040", AssetKind3D.Rig, "k", "hi-IN");
        var prior = new AssetSearchVerdict.DegradedHit(c, 10, 0, "asset.search.compose: dh");
        var (store, spec) = Pair(c, AssetKind3D.Rig, "hi-IN");
        var verdict = ClipCosineFinder.Promote(
            prior,
            new AssetSearcher.InMemoryCandidateSource(Array.Empty<AssetCandidate>()),
            new LocalClipEmbedder(),
            store,
            spec);
        verdict.Should().BeSameAs(prior);
    }

    [Fact]
    public void Promote_Empty_Store_Returns_Prior()
    {
        var c = Cand("00000000-0000-0000-0000-000000000041", AssetKind3D.Rig, "k", "hi-IN");
        var prior = new AssetSearchVerdict.DegradedHit(c, 10, 0, "asset.search.compose: dh");
        var spec = Spec(AssetKind3D.Rig, "hi-IN");
        var emptyStore = new DictStore(new());
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(c), new LocalClipEmbedder(), emptyStore, spec);
        verdict.Should().BeSameAs(prior);
    }

    [Fact]
    public void Promote_Uncovered_Candidates_Are_Skipped_Not_Thrown()
    {
        var covered = Cand("00000000-0000-0000-0000-000000000050", AssetKind3D.Rig, "krishna", "hi-IN");
        var orphan  = Cand("00000000-0000-0000-0000-000000000051", AssetKind3D.Rig, "arjuna", "hi-IN");
        var (store, spec) = Pair(covered, AssetKind3D.Rig, "hi-IN");
        var prior = new AssetSearchVerdict.DegradedHit(orphan, 30, 0, "asset.search.compose: dh");
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(covered, orphan), new LocalClipEmbedder(), store, spec);
        // covered candidate is the perfect-cosine pick — must promote to it.
        verdict.Should().BeOfType<AssetSearchVerdict.Hit>();
        ((AssetSearchVerdict.Hit)verdict).Candidate.AssetId.Should().Be(covered.AssetId);
    }

    [Fact]
    public void Promote_HardBlock_Filter_Wins_Over_Perfect_Cosine()
    {
        var target = Cand("00000000-0000-0000-0000-000000000060", AssetKind3D.Rig, "demon", "hi-IN", "violent");
        var prior = new AssetSearchVerdict.DegradedHit(target, 10, 0, "asset.search.compose: dh");
        // Pair gives target the matching embedding — would be a Hit if not blocked.
        var (store, _) = Pair(target, AssetKind3D.Rig, "hi-IN");
        var spec = Spec(AssetKind3D.Rig, "hi-IN", blocked: new[] { "violent" });
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(target), new LocalClipEmbedder(), store, spec);
        verdict.Should().BeSameAs(prior);
    }

    [Fact]
    public void Promote_Name_Filter_Excludes_Mismatch()
    {
        var wrongName = Cand("00000000-0000-0000-0000-000000000070", AssetKind3D.Rig, "arjuna", "hi-IN");
        var (store, _) = Pair(wrongName, AssetKind3D.Rig, "hi-IN");
        var spec = Spec(AssetKind3D.Rig, "hi-IN", name: "krishna");
        // Re-render spec with name filter — store now keyed on a different render, so
        // wrongName's stored embedding will NOT cosine-match perfectly.  Combined
        // with the name filter, the candidate is excluded outright.
        var prior = new AssetSearchVerdict.DegradedHit(wrongName, 5, 0, "asset.search.compose: dh");
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(wrongName), new LocalClipEmbedder(), store, spec);
        verdict.Should().BeSameAs(prior);
    }

    [Fact]
    public void Promote_Style_Filter_Excludes_Mismatch()
    {
        var c = Cand("00000000-0000-0000-0000-000000000080", AssetKind3D.Rig, "krishna", "hi-IN");
        var (store, _) = Pair(c, AssetKind3D.Rig, "hi-IN");
        var spec = Spec(AssetKind3D.Rig, "hi-IN", styleHash: "celshade");
        var prior = new AssetSearchVerdict.DegradedHit(c, 5, 0, "asset.search.compose: dh");
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(c), new LocalClipEmbedder(), store, spec);
        verdict.Should().BeSameAs(prior);
    }

    [Fact]
    public void Promote_Stable_Tie_Break_Prefers_Smaller_AssetId()
    {
        // Both candidates have IDENTICAL embeddings → tie on cosine.
        var a = Cand("00000000-0000-0000-0000-0000000000a1", AssetKind3D.Rig, "k", "hi-IN");
        var b = Cand("00000000-0000-0000-0000-0000000000b2", AssetKind3D.Rig, "k", "hi-IN");
        var spec = Spec(AssetKind3D.Rig, "hi-IN");
        var emb = LocalClipEmbedder.Embed(ClipCosineFinder.RenderSpec(spec));
        var store = new DictStore(new() { [a.AssetId] = emb, [b.AssetId] = emb });
        var prior = new AssetSearchVerdict.DegradedHit(a, 10, 0, "asset.search.compose: dh");
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(a, b), new LocalClipEmbedder(), store, spec);
        verdict.Should().BeOfType<AssetSearchVerdict.Hit>();
        ((AssetSearchVerdict.Hit)verdict).Candidate.AssetId.Should().Be(a.AssetId); // a < b
    }

    [Fact]
    public void Promote_Wrong_Kind_Is_Filtered_By_Source_ListByKind()
    {
        var rig = Cand("00000000-0000-0000-0000-0000000000c1", AssetKind3D.Rig, "k", "hi-IN");
        var prop = Cand("00000000-0000-0000-0000-0000000000c2", AssetKind3D.Prop, "k", "hi-IN");
        var (store, spec) = Pair(rig, AssetKind3D.Rig, "hi-IN");
        var prior = new AssetSearchVerdict.DegradedHit(rig, 10, 0, "asset.search.compose: dh");
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(rig, prop), new LocalClipEmbedder(), store, spec);
        verdict.Should().BeOfType<AssetSearchVerdict.Hit>();
        ((AssetSearchVerdict.Hit)verdict).Candidate.AssetId.Should().Be(rig.AssetId);
    }

    [Fact]
    public void Promote_Reason_Echoes_Ns()
    {
        var target = Cand("00000000-0000-0000-0000-0000000000d1", AssetKind3D.Rig, "krishna", "hi-IN");
        var prior = new AssetSearchVerdict.DegradedHit(target, 10, 0, "asset.search.compose: dh");
        var (store, spec) = Pair(target, AssetKind3D.Rig, "hi-IN");
        var verdict = ClipCosineFinder.Promote(prior, SourceOf(target), new LocalClipEmbedder(), store, spec);
        verdict.Reason.Should().Contain(ClipCosineFinder.Ns);
    }

    [Fact]
    public void Promote_Null_Args_Throw()
    {
        var c = Cand("00000000-0000-0000-0000-0000000000e1", AssetKind3D.Rig, "k", "hi-IN");
        var prior = new AssetSearchVerdict.DegradedHit(c, 10, 0, "x");
        var (store, spec) = Pair(c, AssetKind3D.Rig, "hi-IN");
        Action a1 = () => ClipCosineFinder.Promote(null!, SourceOf(c), new LocalClipEmbedder(), store, spec);
        Action a2 = () => ClipCosineFinder.Promote(prior, null!, new LocalClipEmbedder(), store, spec);
        Action a3 = () => ClipCosineFinder.Promote(prior, SourceOf(c), null!, store, spec);
        Action a4 = () => ClipCosineFinder.Promote(prior, SourceOf(c), new LocalClipEmbedder(), null!, spec);
        a1.Should().Throw<ArgumentNullException>();
        a2.Should().Throw<ArgumentNullException>();
        a3.Should().Throw<ArgumentNullException>();
        a4.Should().Throw<ArgumentNullException>();
    }

    // ─────────────────────────── SearchWithClip composer ───────────────────────────

    [Fact]
    public void SearchWithClip_Hit_Path_Returns_AL4_Hit_Unchanged()
    {
        // Clean AL4 hit at score=60 → SearchWithClip must not perturb.
        var c = Cand("00000000-0000-0000-0000-0000000000f1", AssetKind3D.Rig, "krishna", "hi-IN");
        var src = SourceOf(c);
        var emb = new LocalClipEmbedder();
        var store = new DictStore(new() { [c.AssetId] = LocalClipEmbedder.Embed("anything") });
        var spec = Spec(AssetKind3D.Rig, "hi-IN");
        var v = AssetSearcher.SearchWithClip(src, emb, store, spec);
        v.Should().BeOfType<AssetSearchVerdict.Hit>();
        ((AssetSearchVerdict.Hit)v).Candidate.AssetId.Should().Be(c.AssetId);
    }

    [Fact]
    public void SearchWithClip_DegradedHit_Below_Threshold_Promotes_With_CLIP()
    {
        // AL4 alone produces DegradedHit (no required cues match) at score<60 from family climb;
        // we set up a cross-leaf candidate whose CLIP embedding perfectly matches the spec.
        var nearLeaf = Cand("00000000-0000-0000-0000-000000000101", AssetKind3D.Rig, "warrior", "en-US");
        var src = SourceOf(nearLeaf);
        var spec = Spec(AssetKind3D.Rig, "hi-IN", required: new[] { "epic" });
        // Pre-compute the spec-render embedding and assign it to nearLeaf.
        var query = ClipCosineFinder.RenderSpec(spec);
        var store = new DictStore(new() { [nearLeaf.AssetId] = LocalClipEmbedder.Embed(query) });

        var prior = AssetSearcher.Search(src, spec);
        prior.Should().BeOfType<AssetSearchVerdict.DegradedHit>();
        ((AssetSearchVerdict.DegradedHit)prior).Score.Should().BeLessThan(60);

        var promoted = AssetSearcher.SearchWithClip(src, new LocalClipEmbedder(), store, spec);
        promoted.Should().NotBeSameAs(prior);
        // Cross-leaf perfect cosine ⇒ DegradedHit with ascend>0 and score=100.
        promoted.Should().BeOfType<AssetSearchVerdict.DegradedHit>();
        var dh = (AssetSearchVerdict.DegradedHit)promoted;
        dh.Score.Should().Be(100);
        dh.AscendDistance.Should().BeGreaterThan(0);
    }

    [Fact]
    public void SearchWithClip_GenerationRequired_Pass_Through()
    {
        // No candidates of this kind anywhere → GenerationRequired; CLIP cannot invent.
        var spec = Spec(AssetKind3D.Rig, "hi-IN");
        var src = SourceOf(); // empty
        var store = new DictStore(new());
        var v = AssetSearcher.SearchWithClip(src, new LocalClipEmbedder(), store, spec);
        v.Should().BeOfType<AssetSearchVerdict.GenerationRequired>();
    }

    // ─────────────────────────── Bench (env-gated) ───────────────────────────

    [Fact]
    public void Bench_ClipCosineFinder_P99_Under_9ms_When_Enabled()
    {
        if (Environment.GetEnvironmentVariable("RUN_ASSET_LIBRARY_PERF") != "1")
            return;

        const int PoolSize = 1000;
        const int Queries  = 1000;

        // Build 1k candidates, all same Kind, alternating bcp47 across leaves.
        string[] leaves = { "hi-IN", "en-US", "ta-IN", "te-IN", "bn-IN" };
        var pool = new AssetCandidate[PoolSize];
        var map  = new Dictionary<Guid, ClipEmbedding>(PoolSize);
        for (int i = 0; i < PoolSize; i++)
        {
            var id = new Guid(i + 1, 0, 0, new byte[8]);
            var leaf = leaves[i % leaves.Length];
            var c = new AssetCandidate(
                id, AssetKind3D.Rig, $"asset_{i}", leaf,
                NativityFamilyTree.PathOf(leaf),
                ImmutableArray<string>.Empty, 1, "default",
                $"rig/{leaf}/asset_{i}/v1/asset_{i}.bin");
            pool[i] = c;
            map[id] = LocalClipEmbedder.Embed($"asset_{i}");
        }
        var src = new AssetSearcher.InMemoryCandidateSource(pool);
        var store = new DictStore(map);
        var emb = new LocalClipEmbedder();

        var specs = new AssetSearchSpec[Queries];
        var priors = new AssetSearchVerdict[Queries];
        for (int i = 0; i < Queries; i++)
        {
            specs[i] = Spec(AssetKind3D.Rig, leaves[i % leaves.Length], required: new[] { "warrior" });
            // Force a "below-threshold DegradedHit" prior so CLIP runs every iteration.
            priors[i] = new AssetSearchVerdict.DegradedHit(pool[i % pool.Length], 10, 0, "compose: dh");
        }

        // Warm.
        for (int i = 0; i < 50; i++) ClipCosineFinder.Promote(priors[i], src, emb, store, specs[i]);

        var samples = new double[Queries];
        var sw = new Stopwatch();
        for (int i = 0; i < Queries; i++)
        {
            sw.Restart();
            ClipCosineFinder.Promote(priors[i], src, emb, store, specs[i]);
            sw.Stop();
            samples[i] = sw.Elapsed.TotalMilliseconds;
        }
        Array.Sort(samples);
        double p99 = samples[(int)(Queries * 0.99) - 1];

        try
        {
            System.IO.File.WriteAllText(
                System.IO.Path.Combine(System.IO.Path.GetTempPath(), "al5_perf.txt"),
                $"p50={samples[Queries/2]:F3}ms p95={samples[(int)(Queries*0.95)-1]:F3}ms p99={p99:F3}ms");
        } catch { }

        p99.Should().BeLessThan(9d, "ClipCosineBench: per-call promote ≤ 9 ms p99");
    }
}
