// Bharat Cinema OS · Tier 6.4 · Stream12 Cpbr + Erse lock gate.
// Env: RUN_TIER6_4_BOUNDARY_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.PillarBoundary.V1;
using Xunit;

namespace StackDiscipline.Tier64BoundaryLockGate;

public sealed class Tier64BoundaryLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_4_BOUNDARY_LOCK") == "1";

    private static string H(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    private static CrossPillarBoundaryReceipt MakeReceipt(long seq, string beat, PillarId src, PillarId dst, string label = "x")
    {
        var inv = new[]
        {
            new BoundaryInvariantCheck("identity-hash-bound",   true),
            new BoundaryInvariantCheck("beat-index-matches",    true),
            new BoundaryInvariantCheck("rsa-signature-verifies", true),
        };
        return CrossPillarBoundaryReceiptSigner.Mint(seq, beat, src, dst, H($"src-{seq}-{label}"), H($"dst-{seq}-{label}"), inv, D, E, N);
    }

    // ---- structural pins ----

    [Fact] public void Schemas_Pinned()
    {
        CrossPillarBoundaryReceipt.SchemaTag.Should().Be("cinema.pillar.boundary.receipt.v1");
        EpisodicReceiptSync.SchemaTag       .Should().Be("cinema.pillar.boundary.episodic.sync.v1");
        CrossPillarBoundaryReceipt.PillarCount.Should().Be(6);
    }

    [Fact] public void Namespaces_Pinned()
    {
        CrossPillarBoundaryReceiptSigner.Ns.Should().Be("cinema.pillar.boundary.receipt");
        EpisodicReceiptSyncSigner       .Ns.Should().Be("cinema.pillar.boundary.episodic.sync");
    }

    [Fact] public void PillarId_Six_Contiguous()
    {
        Enum.GetValues<PillarId>().Select(v => (int)v).OrderBy(x => x)
            .Should().Equal(Enumerable.Range(1, 6));
    }

    // ---- env-gated ----

    [Fact] public void Cpbr_Mint_Verify_RoundTrip()
    {
        if (!Active) return;
        var r = MakeReceipt(0, "beat-0", PillarId.Brf, PillarId.Performance);
        CrossPillarBoundaryReceiptSigner.Verify(r, E, N).Should().BeTrue();
        r.Invariants.Should().HaveCount(3);
    }

    [Fact] public void Cpbr_Rejects_Failing_Invariant()
    {
        if (!Active) return;
        var inv = new[]
        {
            new BoundaryInvariantCheck("a-name", true),
            new BoundaryInvariantCheck("b-name", false),
        };
        Action act = () => CrossPillarBoundaryReceiptSigner.Mint(0, "b", PillarId.Brf, PillarId.Performance, H("s"), H("t"), inv, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*invariant-failed*");
    }

    [Fact] public void Cpbr_Rejects_Self_Loop()
    {
        if (!Active) return;
        var inv = new[] { new BoundaryInvariantCheck("x-name", true) };
        Action act = () => CrossPillarBoundaryReceiptSigner.Mint(0, "b", PillarId.Brf, PillarId.Brf, H("s"), H("t"), inv, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*pillar-self-loop*");
    }

    [Fact] public void Cpbr_Rejects_Duplicate_Invariant_Name()
    {
        if (!Active) return;
        var inv = new[]
        {
            new BoundaryInvariantCheck("dup-name", true),
            new BoundaryInvariantCheck("dup-name", true),
        };
        Action act = () => CrossPillarBoundaryReceiptSigner.Mint(0, "b", PillarId.Brf, PillarId.Performance, H("s"), H("t"), inv, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*invariant-duplicate*");
    }

    [Fact] public void Cpbr_Tamper_Hash_Breaks_Verify()
    {
        if (!Active) return;
        var r = MakeReceipt(0, "beat-0", PillarId.Brf, PillarId.Performance);
        var forged = r with { SourceArtifactHashHex = H("forged") };
        CrossPillarBoundaryReceiptSigner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Erse_Sync_Verify_RoundTrip()
    {
        if (!Active) return;
        var receipts = new[]
        {
            MakeReceipt(0, "beat-0", PillarId.Brf,           PillarId.Performance),
            MakeReceipt(1, "beat-0", PillarId.Performance,   PillarId.Environment),
            MakeReceipt(2, "beat-0", PillarId.Environment,   PillarId.SymbolicVfx),
            MakeReceipt(3, "beat-0", PillarId.EmergentScore, PillarId.Lipsync),
        };
        var s = EpisodicReceiptSyncSigner.Synchronize("episode-001", receipts, D, E, N);
        EpisodicReceiptSyncSigner.Verify(s, E, N).Should().BeTrue();
        s.PrevHashChain.Should().HaveCount(4);
        s.PrevHashChain[0].Should().Be("");
        s.EpisodicRootHashBlake2bHex.Length.Should().Be(64);
    }

    [Fact] public void Erse_Rejects_Sequence_Gap()
    {
        if (!Active) return;
        var receipts = new[]
        {
            MakeReceipt(0, "beat-0", PillarId.Brf, PillarId.Performance),
            MakeReceipt(2, "beat-0", PillarId.Performance, PillarId.Environment),
        };
        Action act = () => EpisodicReceiptSyncSigner.Synchronize("ep", receipts, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*sequence-gap*");
    }

    [Fact] public void Erse_Rejects_Unverified_Receipt()
    {
        if (!Active) return;
        var r0 = MakeReceipt(0, "b", PillarId.Brf, PillarId.Performance);
        var r1 = MakeReceipt(1, "b", PillarId.Performance, PillarId.Environment);
        var forged = r1 with { BeatId = "different" };
        Action act = () => EpisodicReceiptSyncSigner.Synchronize("ep", new[] { r0, forged }, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*receipt-unverified*");
    }

    [Fact] public void Erse_Root_Sensitive_To_Any_Receipt_Change()
    {
        if (!Active) return;
        var rsA = new[]
        {
            MakeReceipt(0, "b", PillarId.Brf, PillarId.Performance, "A"),
            MakeReceipt(1, "b", PillarId.Performance, PillarId.Environment, "A"),
        };
        var rsB = new[]
        {
            MakeReceipt(0, "b", PillarId.Brf, PillarId.Performance, "A"),
            MakeReceipt(1, "b", PillarId.Performance, PillarId.Environment, "B"),  // different
        };
        var sA = EpisodicReceiptSyncSigner.Synchronize("ep", rsA, D, E, N);
        var sB = EpisodicReceiptSyncSigner.Synchronize("ep", rsB, D, E, N);
        sA.EpisodicRootHashBlake2bHex.Should().NotBe(sB.EpisodicRootHashBlake2bHex);
    }

    [Fact] public void Erse_Tamper_Chain_Breaks_Verify()
    {
        if (!Active) return;
        var rs = new[]
        {
            MakeReceipt(0, "b", PillarId.Brf, PillarId.Performance),
            MakeReceipt(1, "b", PillarId.Performance, PillarId.Environment),
        };
        var s = EpisodicReceiptSyncSigner.Synchronize("ep", rs, D, E, N);
        var chain = s.PrevHashChain.ToList();
        chain[1] = H("forged-chain");
        var forged = s with { PrevHashChain = chain };
        EpisodicReceiptSyncSigner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Replay_Deterministic_25()
    {
        if (!Active) return;
        var build = () => new[]
        {
            MakeReceipt(0, "b", PillarId.Brf, PillarId.Performance),
            MakeReceipt(1, "b", PillarId.Performance, PillarId.Environment),
            MakeReceipt(2, "b", PillarId.Environment, PillarId.SymbolicVfx),
        };
        var first = EpisodicReceiptSyncSigner.Synchronize("ep", build(), D, E, N);
        for (int i = 0; i < 25; i++)
        {
            var s = EpisodicReceiptSyncSigner.Synchronize("ep", build(), D, E, N);
            s.SyncHashBlake2bHex.Should().Be(first.SyncHashBlake2bHex);
            s.EpisodicRootHashBlake2bHex.Should().Be(first.EpisodicRootHashBlake2bHex);
        }
    }
}
