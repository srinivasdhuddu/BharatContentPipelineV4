// Bharat Cinema OS · Tier 6.5-closer / EFS alias + Matrix221 coverage lock gate.
// Env: RUN_TIER6_CLOSER_EFS_COVERAGE_LOCK=1
// (Class name uses "Closer" — no "live" substring.)
//
// Seals:
//   - E36 EFS strict-Ns alias `cinema.efs.field` wrapping verified
//     EnvironmentDelta (+ optional verified AcousticFieldDelta)
//   - Matrix221 All-221 Coverage Validator `cinema.matrix.221.coverage`
//     proving every (story×nativity) pair appears exactly once

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Aft.V1;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Efs.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Matrix221.V1.Bundle;
using SharedLibrary.Intelligence.Matrix221.V1.Cell;
using SharedLibrary.Intelligence.Matrix221.V1.Coverage;
using SharedLibrary.Intelligence.Runtime.Env.V1;
using Xunit;

namespace StackDiscipline.Tier6CloserEfsCoverageLockGate;

public sealed class Tier6CloserEfsCoverageLockGate
{
    private const string NsEfs = "cinema.efs.field";
    private const string NsCov = "cinema.matrix.221.coverage";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_CLOSER_EFS_COVERAGE_LOCK") == "1";

    private static EnsEmotionalTensor MakeEns(string beatId) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Assemble(
            beatId, 0.5, 0.6, 0.2, 0.4, 0.5, 0.2, 0.6, 0.3), D, E, N);

    private static EnvironmentDelta MakeEnv(string beatId) =>
        EnvironmentParticipation.Derive(MakeEns(beatId), seed: 42, D, E, N);

    private static AcousticFieldDelta MakeAft(string beatId) =>
        AcousticFieldTensorDeriver.Derive(MakeEns(beatId), D, E, N);

    private static MatrixSeedBundle MakeBundle()
    {
        var story = Enumerable.Range(1, 13).Select(i => "S" + i.ToString("D2")).ToImmutableArray();
        var nativity = Enum.GetValues<NativityLane>().Select(l => l.Tag()).ToImmutableArray();
        var b = MatrixSeedBundleSigner.Assemble(masterSeedMicro: 1_000_001, story, nativity);
        return MatrixSeedBundleSigner.Sign(b, D, E, N);
    }

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Schema_Efs_Pinned() =>
        EfsEnvironmentFieldDelta.SchemaTag.Should().Be("cinema.efs.field.v1");
    [Fact] public void Ns_Efs_Pinned() =>
        EfsEnvironmentFieldDeltaSigner.Ns.Should().Be(NsEfs);
    [Fact] public void Schema_Coverage_Pinned() =>
        MatrixAll221CoverageProof.SchemaTag.Should().Be("cinema.matrix.221.coverage.v1");
    [Fact] public void Ns_Coverage_Pinned() =>
        MatrixAll221CoverageValidator.Ns.Should().Be(NsCov);
    [Fact] public void Coverage_Constants_Pinned()
    {
        MatrixAll221CoverageProof.RequiredCellCount.Should().Be(221);
        MatrixAll221CoverageProof.RequiredStoryCount.Should().Be(13);
        MatrixAll221CoverageProof.RequiredNativityCount.Should().Be(17);
    }

    // ── EFS alias env-gated ──────────────────────────────────────────
    [Fact] public void Efs_Wrap_Without_Aft_Verifies()
    {
        if (!Active) return;
        var env = MakeEnv("b-efs-1");
        var a = EfsEnvironmentFieldDeltaSigner.Wrap(env, null, D, E, N);
        EfsEnvironmentFieldDeltaSigner.Verify(a, E, N).Should().BeTrue();
        a.HasAcousticField.Should().BeFalse();
        a.EnvironmentDeltaHashBlake2b.Should().Be(env.DeltaHashBlake2b);
        a.AcousticFieldDeltaHashBlake2b.Should().BeEmpty();
    }

    [Fact] public void Efs_Wrap_With_Aft_Verifies()
    {
        if (!Active) return;
        var env = MakeEnv("b-efs-2");
        var aft = MakeAft("b-efs-2");
        var a = EfsEnvironmentFieldDeltaSigner.Wrap(env, aft, D, E, N);
        EfsEnvironmentFieldDeltaSigner.Verify(a, E, N).Should().BeTrue();
        a.HasAcousticField.Should().BeTrue();
        a.AcousticFieldDeltaHashBlake2b.Should().Be(aft.FieldHashBlake2b);
    }

    [Fact] public void Efs_Determinism()
    {
        if (!Active) return;
        var env = MakeEnv("b-efs-det");
        var x = EfsEnvironmentFieldDeltaSigner.Wrap(env, null, D, E, N);
        var y = EfsEnvironmentFieldDeltaSigner.Wrap(env, null, D, E, N);
        x.AliasHashBlake2b.Should().Be(y.AliasHashBlake2b);
        x.SignatureHex.Should().Be(y.SignatureHex);
    }

    [Fact] public void Efs_BeatId_Mismatch_Refused()
    {
        if (!Active) return;
        var env = MakeEnv("b-x");
        var aft = MakeAft("b-y");
        var act = () => EfsEnvironmentFieldDeltaSigner.Wrap(env, aft, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{NsEfs}/beat-id-mismatch*");
    }

    [Fact] public void Efs_Unverified_Env_Refused()
    {
        if (!Active) return;
        var env = MakeEnv("b-bad-env") with { DeltaHashBlake2b = new string('0', 64) };
        var act = () => EfsEnvironmentFieldDeltaSigner.Wrap(env, null, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{NsEfs}/env-unverified*");
    }

    [Fact] public void Efs_Tamper_EnvHash_Breaks_Verify()
    {
        if (!Active) return;
        var env = MakeEnv("b-tmp");
        var a = EfsEnvironmentFieldDeltaSigner.Wrap(env, null, D, E, N);
        var bad = a with { EnvironmentDeltaHashBlake2b = new string('F', 64) };
        EfsEnvironmentFieldDeltaSigner.Verify(bad, E, N).Should().BeFalse();
    }

    // ── Matrix221 coverage env-gated ─────────────────────────────────
    [Fact] public void Coverage_All_221_From_Expanded_Bundle_Verifies()
    {
        if (!Active) return;
        var bundle = MakeBundle();
        var cells = MatrixSeedBundleExpander.Expand(bundle, D, E, N);
        cells.Length.Should().Be(221);
        var proof = MatrixAll221CoverageValidator.ProveCoverage(bundle, cells, D, E, N);
        MatrixAll221CoverageValidator.Verify(proof, E, N).Should().BeTrue();
        proof.CellCount.Should().Be(221);
        proof.DistinctStoryAxisCount.Should().Be(13);
        proof.DistinctNativityAxisCount.Should().Be(17);
    }

    [Fact] public void Coverage_Determinism_Replay()
    {
        if (!Active) return;
        var bundle = MakeBundle();
        var cells = MatrixSeedBundleExpander.Expand(bundle, D, E, N);
        var a = MatrixAll221CoverageValidator.ProveCoverage(bundle, cells, D, E, N);
        var b = MatrixAll221CoverageValidator.ProveCoverage(bundle, cells, D, E, N);
        a.ProofHashBlake2b.Should().Be(b.ProofHashBlake2b);
        a.CellHashesMerkleBlake2b.Should().Be(b.CellHashesMerkleBlake2b);
    }

    [Fact] public void Coverage_Duplicate_Pair_Rejected()
    {
        if (!Active) return;
        var bundle = MakeBundle();
        var cells = MatrixSeedBundleExpander.Expand(bundle, D, E, N);
        // Replace cell 0 with a duplicate of cell 1 (same axes) — signed but duplicate pair.
        var dupSource = cells[1];
        var dup = MatrixCellSigner.Sign(
            MatrixCellSigner.Assemble(dupSource.StoryAxisTag, dupSource.NativityAxisTag, dupSource.SeedMicro + 1),
            D, E, N);
        var tampered = cells.SetItem(0, dup);
        var act = () => MatrixAll221CoverageValidator.ProveCoverage(bundle, tampered, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{NsCov}/duplicate-pair*");
    }

    [Fact] public void Coverage_Wrong_Cell_Count_Rejected()
    {
        if (!Active) return;
        var bundle = MakeBundle();
        var cells = MatrixSeedBundleExpander.Expand(bundle, D, E, N);
        var shortArr = cells.RemoveAt(0);
        var act = () => MatrixAll221CoverageValidator.ProveCoverage(bundle, shortArr, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{NsCov}/cell-count-not-221*");
    }

    [Fact] public void Coverage_Unverified_Bundle_Rejected()
    {
        if (!Active) return;
        var bundle = MakeBundle();
        var cells = MatrixSeedBundleExpander.Expand(bundle, D, E, N);
        var bad = bundle with { BundleHashBlake2b = new string('0', 64) };
        var act = () => MatrixAll221CoverageValidator.ProveCoverage(bad, cells, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{NsCov}/bundle-unverified*");
    }

    [Fact] public void Coverage_OutOfBundle_Tag_Rejected()
    {
        if (!Active) return;
        var bundle = MakeBundle();
        var cells = MatrixSeedBundleExpander.Expand(bundle, D, E, N);
        var rogue = MatrixCellSigner.Sign(MatrixCellSigner.Assemble("S99-rogue", "N01", 12345), D, E, N);
        var tampered = cells.SetItem(0, rogue);
        var act = () => MatrixAll221CoverageValidator.ProveCoverage(bundle, tampered, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{NsCov}/story-axis-not-in-bundle*");
    }

    [Fact] public void Coverage_Tamper_CellCount_Breaks_Verify()
    {
        if (!Active) return;
        var bundle = MakeBundle();
        var cells = MatrixSeedBundleExpander.Expand(bundle, D, E, N);
        var p = MatrixAll221CoverageValidator.ProveCoverage(bundle, cells, D, E, N);
        var bad = p with { CellCount = 220 };
        MatrixAll221CoverageValidator.Verify(bad, E, N).Should().BeFalse();
    }
}
