// Bharat Cinema OS · Master substrate ledger lock gate.
//
// Falsifies the MasterSubstrateLedger receipt-of-receipts: pins the
// four major signed substrate manifests under one master signature so
// tampering any child OR the master itself breaks verification.
//
// 14 facts. 2 ungated structural pins. Rest gated on
// RUN_MASTER_SUBSTRATE_LEDGER_LOCK=1.
//
// Reason-trace Ns = "master.substrate.ledger.lock".

namespace StackDiscipline.MasterSubstrate;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.BrotherMemoryVow.V1;
using SharedLibrary.Intelligence.MasterSubstrate.V1;
using SharedLibrary.Intelligence.Pcdu.V1;
using SharedLibrary.Intelligence.Roadmap.V1;
using SharedLibrary.Intelligence.Stack.BeCoverage.V1;
using Xunit;

public sealed class MasterSubstrateLedgerLockGate
{
    public const string Ns      = "master.substrate.ledger.lock";
    public const string EnvFlag = "RUN_MASTER_SUBSTRATE_LEDGER_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        dir.Should().NotBeNull(Reason("repo-root-not-found"));
        return dir!.FullName;
    }

    private static AimLedgerBundle MintAimLedgerFixture()
    {
        var claims = Enumerable.Range(1, 12).Select(i =>
            AimLedgerSigner.MintClaim(
                claimId: i,
                description: $"AIM claim {i} description",
                falsifyingGate: $"AIM claim {i} falsifying gate",
                status: AimClaimReceipt.StatusPassing,
                evidenceReceiptHash: $"evidence-hash-claim-{i:D2}",
                d: D, eExp: E, n: N)).ToList();
        return AimLedgerSigner.MintLedger(claims, D, E, N);
    }

    private static MasterSubstrateLedger MintCanonicalMaster()
    {
        var aimLedger   = MintAimLedgerFixture();
        var aimEvidence = CanonicalAimClaimEvidenceManifest.Mint(D, E, N);
        var beCoverage  = CanonicalBeCoverageManifest.Mint(D, E, N);
        var memory      = MemoryCoverageSigner.Mint(RepoRoot(), D, E, N);
        var roadmap     = CanonicalRoadmapTriggerManifest.Mint(D, E, N);
        return CanonicalMasterSubstrateLedger.MintFromManifests(
            aimLedger, aimEvidence, beCoverage, memory, roadmap, D, E, N);
    }

    // ─── G-MSL-1 (ungated): pins ────────────────────────────────────
    [Fact]
    public void G_MSL_1_pins()
    {
        EnvFlag.Should().Be("RUN_MASTER_SUBSTRATE_LEDGER_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("master.substrate.ledger.lock", Reason("ns-renamed"));
        MasterSubstrateEntry.SchemaTag .Should().Be("rcos.master.substrate.entry.v1",  Reason("entry-schema-renamed"));
        MasterSubstrateLedger.SchemaTag.Should().Be("rcos.master.substrate.ledger.v1", Reason("ledger-schema-renamed"));
        MasterSubstrateLedger.ExpectedEntryCount.Should().Be(5, Reason("entry-count-must-be-5"));
    }

    // ─── G-MSL-2 (ungated): reason-trace + expected child tags ──────
    [Fact]
    public void G_MSL_2_reason_trace_and_child_tags()
    {
        MasterSubstrateLedgerSigner.NsEntry .Should().Be("rcos.master.substrate.entry",  Reason("entry-ns-renamed"));
        MasterSubstrateLedgerSigner.NsLedger.Should().Be("rcos.master.substrate.ledger", Reason("ledger-ns-renamed"));
        MasterSubstrateLedgerSigner.ReasonEntry("x") .Should().StartWith("rcos.master.substrate.entry|",  Reason("entry-reason-prefix"));
        MasterSubstrateLedgerSigner.ReasonLedger("x").Should().StartWith("rcos.master.substrate.ledger|", Reason("ledger-reason-prefix"));

        CanonicalMasterSubstrateLedger.ExpectedChildSchemaTags.Should().Equal(new[]
        {
            "rcos.pcdu.aim.ledger.v1",
            "rcos.pcdu.aim.evidence.manifest.v1",
            "rcos.stack.be-coverage.manifest.v1",
            "cinema.brother.memory.receipt.v1",
            "rcos.roadmap.trigger.manifest.v1",
        }, Reason("child-schema-tag-order-drift"));
        CanonicalMasterSubstrateLedger.ExpectedChildManifestNames.Should().Equal(new[]
        {
            "AimLedgerBundle",
            "AimClaimEvidenceManifest",
            "BeCoverageManifest",
            "MemoryCoverageReceipt",
            "RoadmapTriggerManifest",
        }, Reason("child-manifest-name-order-drift"));
    }

    // ─── G-MSL-3: entry round-trip ──────────────────────────────────
    [Fact]
    public void G_MSL_3_entry_round_trip()
    {
        if (!Active) return;
        var e = MasterSubstrateLedgerSigner.MintEntry(
            orderIndex: 1,
            childManifestName: "TestManifest",
            childSchemaTag:    "rcos.test.v1",
            childMasterHashBlake2b: "DEADBEEF",
            childSignatureHex:      "01",
            d: D, eExp: E, n: N);
        MasterSubstrateLedgerSigner.VerifyEntry(e, E, N).Should().BeTrue(Reason("entry-verify-failed"));
    }

    // ─── G-MSL-4: empty fields rejected at mint ─────────────────────
    [Fact]
    public void G_MSL_4_empty_fields_rejected()
    {
        if (!Active) return;
        var act = () => MasterSubstrateLedgerSigner.MintEntry(
            orderIndex: 1, childManifestName: "", childSchemaTag: "x",
            childMasterHashBlake2b: "x", childSignatureHex: "x",
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*child-manifest-name-empty*",
                        Reason("empty-name-accepted"));
    }

    // ─── G-MSL-5: order-index out of range rejected ─────────────────
    [Fact]
    public void G_MSL_5_order_index_bounds()
    {
        if (!Active) return;
        var act = () => MasterSubstrateLedgerSigner.MintEntry(
            orderIndex: 0, childManifestName: "x", childSchemaTag: "x",
            childMasterHashBlake2b: "x", childSignatureHex: "x",
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*order-index-out-of-range:0*",
                        Reason("zero-order-accepted"));
    }

    // ─── G-MSL-6: canonical master mints + verifies ─────────────────
    [Fact]
    public void G_MSL_6_canonical_master_round_trip()
    {
        if (!Active) return;
        var m = MintCanonicalMaster();
        m.Entries.Count.Should().Be(5, Reason("entry-count-wrong"));
        m.EntryCount.Should().Be(5, Reason("entry-count-field-drift"));
        m.MasterHashBlake2b.Should().NotBeNullOrWhiteSpace(Reason("master-hash-empty"));
        m.SignatureHex.Should().NotBeNullOrWhiteSpace(Reason("master-sig-empty"));
        MasterSubstrateLedgerSigner.VerifyLedger(m, E, N).Should().BeTrue(
            Reason("canonical-master-verify-failed"));
    }

    // ─── G-MSL-7: master pins correct child schema tags in order ────
    [Fact]
    public void G_MSL_7_child_schema_tag_order()
    {
        if (!Active) return;
        var m = MintCanonicalMaster();
        m.Entries.Select(e => e.ChildSchemaTag).Should().Equal(
            CanonicalMasterSubstrateLedger.ExpectedChildSchemaTags,
            Reason("master-pin-order-drift"));
    }

    // ─── G-MSL-8: master pins each child's master-hash + signature ──
    [Fact]
    public void G_MSL_8_master_pins_child_hashes_and_sigs()
    {
        if (!Active) return;
        var aimLedger   = MintAimLedgerFixture();
        var aimEvidence = CanonicalAimClaimEvidenceManifest.Mint(D, E, N);
        var beCoverage  = CanonicalBeCoverageManifest.Mint(D, E, N);
        var memory      = MemoryCoverageSigner.Mint(RepoRoot(), D, E, N);
        var roadmap     = CanonicalRoadmapTriggerManifest.Mint(D, E, N);
        var m = CanonicalMasterSubstrateLedger.MintFromManifests(
            aimLedger, aimEvidence, beCoverage, memory, roadmap, D, E, N);

        m.Entries[0].ChildMasterHashBlake2b.Should().Be(aimLedger.MasterHashBlake2b,    Reason("aim-ledger-hash-drift"));
        m.Entries[0].ChildSignatureHex     .Should().Be(aimLedger.SignatureHex,         Reason("aim-ledger-sig-drift"));
        m.Entries[1].ChildMasterHashBlake2b.Should().Be(aimEvidence.ManifestHashBlake2b,Reason("aim-evidence-hash-drift"));
        m.Entries[1].ChildSignatureHex     .Should().Be(aimEvidence.SignatureHex,       Reason("aim-evidence-sig-drift"));
        m.Entries[2].ChildMasterHashBlake2b.Should().Be(beCoverage.ManifestHashBlake2b, Reason("be-coverage-hash-drift"));
        m.Entries[2].ChildSignatureHex     .Should().Be(beCoverage.SignatureHex,        Reason("be-coverage-sig-drift"));
        m.Entries[3].ChildMasterHashBlake2b.Should().Be(memory.ReceiptHashBlake2b,      Reason("memory-coverage-hash-drift"));
        m.Entries[3].ChildSignatureHex     .Should().Be(memory.SignatureHex,            Reason("memory-coverage-sig-drift"));
        m.Entries[4].ChildMasterHashBlake2b.Should().Be(roadmap.ManifestHashBlake2b,    Reason("roadmap-trigger-hash-drift"));
        m.Entries[4].ChildSignatureHex     .Should().Be(roadmap.SignatureHex,           Reason("roadmap-trigger-sig-drift"));
    }

    // ─── G-MSL-9: tamper any pinned child-hash -> master verify fails ──
    [Fact]
    public void G_MSL_9_tamper_breaks_master()
    {
        if (!Active) return;
        var m = MintCanonicalMaster();
        var entries = m.Entries.ToArray();
        var first = entries[0];
        entries[0] = first with { ChildMasterHashBlake2b = first.ChildMasterHashBlake2b + "00" };
        var tampered = m with { Entries = entries };
        MasterSubstrateLedgerSigner.VerifyLedger(tampered, E, N).Should().BeFalse(
            Reason("tamper-not-detected"));
    }

    // ─── G-MSL-10: order-violation rejected at mint ─────────────────
    [Fact]
    public void G_MSL_10_order_violation_rejected()
    {
        if (!Active) return;
        var entries = Enumerable.Range(1, 5).Select(i =>
            MasterSubstrateLedgerSigner.MintEntry(
                orderIndex: i,
                childManifestName: $"m{i}",
                childSchemaTag:    $"rcos.test.{i}.v1",
                childMasterHashBlake2b: $"hash{i}",
                childSignatureHex:      $"sig{i}",
                d: D, eExp: E, n: N)).ToList();
        (entries[0], entries[1]) = (entries[1], entries[0]);
        var act = () => MasterSubstrateLedgerSigner.MintLedger(entries, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*entry-order-violation*",
                        Reason("order-not-pinned"));
    }

    // ─── G-MSL-11: duplicate child schema rejected ──────────────────
    [Fact]
    public void G_MSL_11_duplicate_child_schema_rejected()
    {
        if (!Active) return;
        var entries = new List<MasterSubstrateEntry>
        {
            MasterSubstrateLedgerSigner.MintEntry(1, "m1", "rcos.test.dup.v1", "h1", "s1", D, E, N),
            MasterSubstrateLedgerSigner.MintEntry(2, "m2", "rcos.test.dup.v1", "h2", "s2", D, E, N),
            MasterSubstrateLedgerSigner.MintEntry(3, "m3", "rcos.test.c.v1",   "h3", "s3", D, E, N),
            MasterSubstrateLedgerSigner.MintEntry(4, "m4", "rcos.test.d.v1",   "h4", "s4", D, E, N),
            MasterSubstrateLedgerSigner.MintEntry(5, "m5", "rcos.test.e.v1",   "h5", "s5", D, E, N),
        };
        var act = () => MasterSubstrateLedgerSigner.MintLedger(entries, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*duplicate-child-schema*",
                        Reason("duplicate-schema-accepted"));
    }

    // ─── G-MSL-12: entry-count != 4 rejected ────────────────────────
    [Fact]
    public void G_MSL_12_entry_count_pinned()
    {
        if (!Active) return;
        var entries = Enumerable.Range(1, 3).Select(i =>
            MasterSubstrateLedgerSigner.MintEntry(
                orderIndex: i,
                childManifestName: $"m{i}",
                childSchemaTag:    $"rcos.test.{i}.v1",
                childMasterHashBlake2b: $"h{i}",
                childSignatureHex:      $"s{i}",
                d: D, eExp: E, n: N)).ToList();
        var act = () => MasterSubstrateLedgerSigner.MintLedger(entries, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*entry-count-must-be-5:3*",
                        Reason("entry-count-3-accepted"));
    }

    // ─── G-MSL-13: determinism — same inputs -> same master hash ───
    [Fact]
    public void G_MSL_13_determinism()
    {
        if (!Active) return;
        var a = MintCanonicalMaster();
        var b = MintCanonicalMaster();
        a.MasterHashBlake2b.Should().Be(b.MasterHashBlake2b, Reason("master-hash-non-deterministic"));
        a.SignatureHex     .Should().Be(b.SignatureHex,      Reason("master-sig-non-deterministic"));
    }

    // ─── G-MSL-14: master verify fails on wrong public key ─────────
    [Fact]
    public void G_MSL_14_wrong_key_fails_verify()
    {
        if (!Active) return;
        var m = MintCanonicalMaster();
        MasterSubstrateLedgerSigner.VerifyLedger(m, new BigInteger(3), N).Should().BeFalse(
            Reason("wrong-key-accepted"));
    }
}
