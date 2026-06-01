// Bharat Cinema OS · Tier 2.22 · Matrix221 full 221-cell lock gate.
//
// Pins the existing E10 Matrix221 substrate end-to-end: 13 story axes
// × 17 nativity lanes = 221 cells, deterministic seed-derivation,
// per-cell receipt sig, aggregate merkle, bundle-tamper refusal,
// receipt-count refusal, replay determinism (same bundle → byte-equal
// aggregate hash).
//
// 14 facts. 3 ungated + 11 env-gated under RUN_MATRIX221_FULL_LOCK=1.

namespace StackDiscipline.Matrix221FullLock;

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Matrix221.V1.Aggregate;
using SharedLibrary.Intelligence.Matrix221.V1.Bundle;
using SharedLibrary.Intelligence.Matrix221.V1.Cell;
using SharedLibrary.Intelligence.Matrix221.V1.Receipt;
using SharedLibrary.Intelligence.Matrix221.V1.Runner;
using Xunit;

public sealed class Matrix221FullLockGate
{
    public const string Ns      = "cinema.matrix.221.full.lock";
    public const string EnvFlag = "RUN_MATRIX221_FULL_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static readonly ImmutableArray<string> StoryAxes13 = ImmutableArray.Create(
        "T01-News", "T02-Devotional", "T03-Motivational", "T04-Storytelling",
        "T05-Podcast", "T06-History", "T07-Mythology", "T08-Kids",
        "T09-Explainer", "T10-Filler", "T11-Broll", "T12-Dream", "T13-HeroShot");

    private static readonly ImmutableArray<string> NativityAxes17 = ImmutableArray.Create(
        "N01-Telugu", "N02-Hindi", "N03-Tamil", "N04-Kannada", "N05-Malayalam",
        "N06-Marathi", "N07-Bengali", "N08-Gujarati", "N09-Punjabi", "N10-Odia",
        "N11-Assamese", "N12-EnglishIN", "N13-Sanskrit", "N14-Urdu",
        "N15-Bhojpuri", "N16-Sinhala", "N17-Nepali");

    private static MatrixSeedBundle SignedBundle(long seed = 1_000_000)
    {
        var b = MatrixSeedBundleSigner.Assemble(seed, StoryAxes13, NativityAxes17);
        return MatrixSeedBundleSigner.Sign(b, D, E, N);
    }

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_M221_1_required_counts_pinned()
    {
        MatrixSeedBundle.RequiredStoryCount   .Should().Be(13, Reason("story-count-drift"));
        MatrixSeedBundle.RequiredNativityCount.Should().Be(17, Reason("nativity-count-drift"));
        MatrixSeedBundle.RequiredCellCount    .Should().Be(221, Reason("cell-count-drift"));
    }

    [Fact]
    public void G_M221_2_schema_tags_pinned()
    {
        MatrixSeedBundle       .SchemaTag.Should().Be("cinema.matrix.221.bundle.v1",    Reason("bundle-schema-drift"));
        MatrixCell             .SchemaTag.Should().Be("cinema.matrix.221.cell.v1",      Reason("cell-schema-drift"));
        MatrixCellReceipt      .SchemaTag.Should().Be("cinema.matrix.221.receipt.v1",   Reason("receipt-schema-drift"));
        MatrixAggregateReceipt .SchemaTag.Should().Be("cinema.matrix.221.aggregate.v1", Reason("aggregate-schema-drift"));
    }

    [Fact]
    public void G_M221_3_namespaces_pinned()
    {
        MatrixSeedBundleSigner       .Ns.Should().Be("cinema.matrix.221.bundle",        Reason("bundle-ns-drift"));
        MatrixSeedBundleExpander     .Ns.Should().Be("cinema.matrix.221.bundle.expand", Reason("expand-ns-drift"));
        MatrixCellSigner             .Ns.Should().Be("cinema.matrix.221.cell",          Reason("cell-ns-drift"));
        MatrixCellReceiptSigner      .Ns.Should().Be("cinema.matrix.221.receipt",       Reason("receipt-ns-drift"));
        MatrixAggregateReceiptSigner .Ns.Should().Be("cinema.matrix.221.aggregate",     Reason("aggregate-ns-drift"));
        MatrixRunner                 .Ns.Should().Be("cinema.matrix.221.runner",        Reason("runner-ns-drift"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_M221_4_bundle_assemble_and_sign()
    {
        if (!Active) return;
        var b = SignedBundle();
        MatrixSeedBundleSigner.Verify(b, E, N).Should().BeTrue(Reason("bundle-verify-rejected"));
        b.StoryAxes   .Length.Should().Be(13, Reason("story-axes-not-13"));
        b.NativityAxes.Length.Should().Be(17, Reason("nativity-axes-not-17"));
    }

    [Fact]
    public void G_M221_5_expand_produces_221_cells()
    {
        if (!Active) return;
        var b     = SignedBundle();
        var cells = MatrixSeedBundleExpander.Expand(b, D, E, N);
        cells.Length.Should().Be(221, Reason("cell-count-drift"));
        cells.Select(c => (c.StoryAxisTag, c.NativityAxisTag)).Distinct().Count()
             .Should().Be(221, Reason("cell-uniqueness-drift"));
    }

    [Fact]
    public void G_M221_6_run_all_produces_221_signed_receipts()
    {
        if (!Active) return;
        var b        = SignedBundle();
        var receipts = MatrixRunner.RunAll(b, D, E, N);
        receipts.Length.Should().Be(221, Reason("receipt-count-drift"));
        receipts.All(r => MatrixCellReceiptSigner.Verify(r, E, N))
                .Should().BeTrue(Reason("any-receipt-unsigned"));
        receipts.All(r => r.SelfCertPass).Should().BeTrue(Reason("any-self-cert-fail"));
    }

    [Fact]
    public void G_M221_7_aggregate_seals_all_221()
    {
        if (!Active) return;
        var b        = SignedBundle();
        var receipts = MatrixRunner.RunAll(b, D, E, N);
        var agg      = MatrixAggregateReceiptSigner.Assemble(b, receipts, D, E, N);
        agg.CellCount       .Should().Be(221, Reason("aggregate-count-drift"));
        agg.AllSelfCertPass .Should().BeTrue(Reason("aggregate-not-all-pass"));
        agg.AggregateHashBlake2b.Length.Should().Be(64, Reason("aggregate-hash-length-drift"));
    }

    [Fact]
    public void G_M221_8_replay_determinism_byte_equal_aggregate()
    {
        if (!Active) return;
        var b   = SignedBundle();
        var a1  = MatrixAggregateReceiptSigner.Assemble(b, MatrixRunner.RunAll(b, D, E, N), D, E, N);
        var a2  = MatrixAggregateReceiptSigner.Assemble(b, MatrixRunner.RunAll(b, D, E, N), D, E, N);
        a1.AggregateHashBlake2b     .Should().Be(a2.AggregateHashBlake2b,     Reason("aggregate-nondeterministic"));
        a1.ReceiptsMerkleHashBlake2b.Should().Be(a2.ReceiptsMerkleHashBlake2b, Reason("merkle-nondeterministic"));
    }

    [Fact]
    public void G_M221_9_different_seed_changes_merkle()
    {
        if (!Active) return;
        var a1 = MatrixAggregateReceiptSigner.Assemble(SignedBundle(1_000_000), MatrixRunner.RunAll(SignedBundle(1_000_000), D, E, N), D, E, N);
        var a2 = MatrixAggregateReceiptSigner.Assemble(SignedBundle(2_000_000), MatrixRunner.RunAll(SignedBundle(2_000_000), D, E, N), D, E, N);
        a1.ReceiptsMerkleHashBlake2b.Should().NotBe(a2.ReceiptsMerkleHashBlake2b, Reason("seed-collision-merkle"));
    }

    [Fact]
    public void G_M221_10_short_story_axes_refused()
    {
        if (!Active) return;
        var shortStory = ImmutableArray.Create(StoryAxes13.Take(12).ToArray());
        Action act = () => MatrixSeedBundleSigner.Assemble(1, shortStory, NativityAxes17);
        act.Should().Throw<InvalidOperationException>(Reason("story-count-12-accepted"));
    }

    [Fact]
    public void G_M221_11_short_nativity_axes_refused()
    {
        if (!Active) return;
        var shortNat = ImmutableArray.Create(NativityAxes17.Take(16).ToArray());
        Action act = () => MatrixSeedBundleSigner.Assemble(1, StoryAxes13, shortNat);
        act.Should().Throw<InvalidOperationException>(Reason("nativity-count-16-accepted"));
    }

    [Fact]
    public void G_M221_12_bundle_tamper_breaks_expand()
    {
        if (!Active) return;
        var b   = SignedBundle();
        var bad = b with { BundleHashBlake2b = new string('0', b.BundleHashBlake2b.Length) };
        Action act = () => MatrixSeedBundleExpander.Expand(bad, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("tampered-bundle-expanded"));
    }

    [Fact]
    public void G_M221_13_aggregate_refuses_short_receipt_list()
    {
        if (!Active) return;
        var b        = SignedBundle();
        var receipts = MatrixRunner.RunAll(b, D, E, N);
        var shorter  = ImmutableArray.Create(receipts.Take(220).ToArray());
        Action act   = () => MatrixAggregateReceiptSigner.Assemble(b, shorter, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("count-220-accepted"));
    }

    [Fact]
    public void G_M221_14_master_seed_non_positive_refused()
    {
        if (!Active) return;
        Action zero = () => MatrixSeedBundleSigner.Assemble(0, StoryAxes13, NativityAxes17);
        zero.Should().Throw<InvalidOperationException>(Reason("master-seed-zero-accepted"));
        Action neg  = () => MatrixSeedBundleSigner.Assemble(-1, StoryAxes13, NativityAxes17);
        neg .Should().Throw<InvalidOperationException>(Reason("master-seed-negative-accepted"));
    }
}
