// Bharat Cinema OS · PCDU AIM-claim evidence-binding lock gate.
//
// Falsifies the AimClaimEvidenceBinding + AimClaimEvidenceManifest
// substrate AND the CanonicalAimClaimEvidenceManifest binding-table.
//
// 14 facts. 2 ungated structural pins (G-PCDU-AIM-EV-1/2). Rest gated
// on RUN_PCDU_AIM_EVIDENCE_LOCK=1.
//
// Reason-trace Ns = "pcdu.aim.evidence.lock".

namespace StackDiscipline.PcduAimEvidence;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pcdu.V1;
using Xunit;

public sealed class AimClaimEvidenceBindingLockGate
{
    public const string Ns      = "pcdu.aim.evidence.lock";
    public const string EnvFlag = "RUN_PCDU_AIM_EVIDENCE_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    // Walk up from test-bin to repo root (BharatContentPipelineV3.slnx).
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        dir.Should().NotBeNull(Reason("repo-root-not-found"));
        return dir!.FullName;
    }

    // ─── G-PCDU-AIM-EV-1 (ungated): pins ─────────────────────────────
    [Fact]
    public void G_PCDU_AIM_EV_1_pins()
    {
        EnvFlag.Should().Be("RUN_PCDU_AIM_EVIDENCE_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("pcdu.aim.evidence.lock", Reason("ns-renamed"));
        AimClaimEvidenceBinding.SchemaTag.Should().Be("rcos.pcdu.aim.evidence.binding.v1",
            Reason("binding-schema-renamed"));
        AimClaimEvidenceManifest.SchemaTag.Should().Be("rcos.pcdu.aim.evidence.manifest.v1",
            Reason("manifest-schema-renamed"));
        AimClaimEvidenceManifest.ExpectedBindingCount.Should().Be(12,
            Reason("binding-count-must-be-12"));
        AimClaimEvidenceBinding.StatusShipped.Should().Be("shipped",
            Reason("status-shipped-renamed"));
        AimClaimEvidenceBinding.StatusSubstrateOnly.Should().Be("substrate-only",
            Reason("status-substrate-only-renamed"));
        AimClaimEvidenceBinding.StatusStage2.Should().Be("stage-2",
            Reason("status-stage-2-renamed"));
    }

    // ─── G-PCDU-AIM-EV-2 (ungated): reason-trace family ─────────────
    [Fact]
    public void G_PCDU_AIM_EV_2_reason_echoes_ns()
    {
        AimClaimEvidenceBindingSigner.NsBinding
            .Should().Be("rcos.pcdu.aim.evidence.binding", Reason("binding-ns-renamed"));
        AimClaimEvidenceBindingSigner.NsManifest
            .Should().Be("rcos.pcdu.aim.evidence.manifest", Reason("manifest-ns-renamed"));
        AimClaimEvidenceBindingSigner.ReasonBinding("x")
            .Should().StartWith("rcos.pcdu.aim.evidence.binding|", Reason("binding-reason-prefix"));
        AimClaimEvidenceBindingSigner.ReasonManifest("x")
            .Should().StartWith("rcos.pcdu.aim.evidence.manifest|", Reason("manifest-reason-prefix"));
    }

    // ─── G-PCDU-AIM-EV-3: shipped binding mints + verifies ──────────
    [Fact]
    public void G_PCDU_AIM_EV_3_shipped_binding_round_trip()
    {
        if (!Active) return;
        var b = AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 1,
            claimTitle: "test claim",
            substrateRelativePath: "src/Foo/Bar.cs",
            falsifyingGateTestName: "FooLockGate",
            status: AimClaimEvidenceBinding.StatusShipped,
            d: D, eExp: E, n: N);
        b.BindingHashBlake2b.Should().NotBeNullOrWhiteSpace(Reason("hash-empty"));
        b.SignatureHex.Should().NotBeNullOrWhiteSpace(Reason("sig-empty"));
        AimClaimEvidenceBindingSigner.VerifyBinding(b, E, N).Should().BeTrue(Reason("verify-failed"));
    }

    // ─── G-PCDU-AIM-EV-4: substrate-only must omit gate ─────────────
    [Fact]
    public void G_PCDU_AIM_EV_4_substrate_only_rejects_gate()
    {
        if (!Active) return;
        var act = () => AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 4,
            claimTitle: "test",
            substrateRelativePath: "src/X.cs",
            falsifyingGateTestName: "XLockGate",
            status: AimClaimEvidenceBinding.StatusSubstrateOnly,
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*substrate-only-must-have-no-gate-test*",
                        Reason("substrate-only-allowed-gate"));
    }

    // ─── G-PCDU-AIM-EV-5: stage-2 must omit both path + gate ────────
    [Fact]
    public void G_PCDU_AIM_EV_5_stage2_rejects_path()
    {
        if (!Active) return;
        var act = () => AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 4,
            claimTitle: "test",
            substrateRelativePath: "src/X.cs",
            falsifyingGateTestName: "",
            status: AimClaimEvidenceBinding.StatusStage2,
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*stage-2-must-have-no-substrate-path*",
                        Reason("stage-2-allowed-path"));
    }

    // ─── G-PCDU-AIM-EV-6: shipped without path rejected ─────────────
    [Fact]
    public void G_PCDU_AIM_EV_6_shipped_requires_path_and_gate()
    {
        if (!Active) return;
        var act = () => AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 1,
            claimTitle: "test",
            substrateRelativePath: "",
            falsifyingGateTestName: "FooLockGate",
            status: AimClaimEvidenceBinding.StatusShipped,
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*shipped-missing-substrate-path*",
                        Reason("shipped-allowed-empty-path"));
    }

    // ─── G-PCDU-AIM-EV-7: claim-id out-of-range rejected ────────────
    [Fact]
    public void G_PCDU_AIM_EV_7_claim_id_bounds()
    {
        if (!Active) return;
        var act = () => AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 13,
            claimTitle: "x",
            substrateRelativePath: "",
            falsifyingGateTestName: "",
            status: AimClaimEvidenceBinding.StatusStage2,
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*claim-id-out-of-range:13*",
                        Reason("claim-id-13-accepted"));
    }

    // ─── G-PCDU-AIM-EV-8: canonical manifest mints + verifies ───────
    [Fact]
    public void G_PCDU_AIM_EV_8_canonical_manifest_round_trip()
    {
        if (!Active) return;
        var m = CanonicalAimClaimEvidenceManifest.Mint(D, E, N);
        m.Bindings.Count.Should().Be(12, Reason("binding-count-wrong"));
        m.ManifestHashBlake2b.Should().NotBeNullOrWhiteSpace(Reason("manifest-hash-empty"));
        m.SignatureHex.Should().NotBeNullOrWhiteSpace(Reason("manifest-sig-empty"));
        AimClaimEvidenceBindingSigner.VerifyManifest(m, E, N).Should().BeTrue(
            Reason("canonical-manifest-verify-failed"));
    }

    // ─── G-PCDU-AIM-EV-9: every binding's substrate file exists on disk ──
    [Fact]
    public void G_PCDU_AIM_EV_9_substrate_paths_exist()
    {
        if (!Active) return;
        var root = RepoRoot();
        var m = CanonicalAimClaimEvidenceManifest.Mint(D, E, N);

        var missing = new List<string>();
        foreach (var b in m.Bindings)
        {
            if (b.Status == AimClaimEvidenceBinding.StatusStage2) continue;
            if (string.IsNullOrEmpty(b.SubstrateRelativePath))    continue;
            var abs = Path.Combine(root, b.SubstrateRelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(abs)) missing.Add($"claim-{b.ClaimId}:{b.SubstrateRelativePath}");
        }
        missing.Should().BeEmpty(Reason("substrate-path-missing-on-disk"));
    }

    // ─── G-PCDU-AIM-EV-10: every shipped binding's gate test-class exists ──
    [Fact]
    public void G_PCDU_AIM_EV_10_gate_test_classes_exist()
    {
        if (!Active) return;
        var root = RepoRoot();
        var gateDir = Path.Combine(root, "tests", "StackDiscipline");
        Directory.Exists(gateDir).Should().BeTrue(Reason("stack-discipline-dir-missing"));

        var m = CanonicalAimClaimEvidenceManifest.Mint(D, E, N);
        var missing = new List<string>();
        foreach (var b in m.Bindings)
        {
            if (b.Status != AimClaimEvidenceBinding.StatusShipped) continue;
            var gateFile = Path.Combine(gateDir, $"{b.FalsifyingGateTestName}.cs");
            if (!File.Exists(gateFile))
                missing.Add($"claim-{b.ClaimId}:{b.FalsifyingGateTestName}");
        }
        missing.Should().BeEmpty(Reason("gate-test-file-missing-on-disk"));
    }

    // ─── G-PCDU-AIM-EV-11: tamper any binding -> manifest verify fails ──
    [Fact]
    public void G_PCDU_AIM_EV_11_tamper_breaks_manifest()
    {
        if (!Active) return;
        var m = CanonicalAimClaimEvidenceManifest.Mint(D, E, N);
        var tamperedBindings = m.Bindings.ToArray();
        var first = tamperedBindings[0];
        tamperedBindings[0] = first with { ClaimTitle = first.ClaimTitle + "-tampered" };
        var tampered = m with { Bindings = tamperedBindings };
        AimClaimEvidenceBindingSigner.VerifyManifest(tampered, E, N).Should().BeFalse(
            Reason("tamper-not-detected"));
    }

    // ─── G-PCDU-AIM-EV-12: counts must match status enums ───────────
    [Fact]
    public void G_PCDU_AIM_EV_12_counts_consistent()
    {
        if (!Active) return;
        var m = CanonicalAimClaimEvidenceManifest.Mint(D, E, N);
        m.SubstrateShippedCount.Should().Be(
            m.Bindings.Count(b => b.Status == AimClaimEvidenceBinding.StatusShipped),
            Reason("shipped-count-wrong"));
        m.SubstratePendingCount.Should().Be(
            m.Bindings.Count(b => b.Status == AimClaimEvidenceBinding.StatusSubstrateOnly),
            Reason("substrate-only-count-wrong"));
        m.Stage2DeferredCount.Should().Be(
            m.Bindings.Count(b => b.Status == AimClaimEvidenceBinding.StatusStage2),
            Reason("stage-2-count-wrong"));
        (m.SubstrateShippedCount + m.SubstratePendingCount + m.Stage2DeferredCount)
            .Should().Be(12, Reason("counts-do-not-sum-to-12"));
    }

    // ─── G-PCDU-AIM-EV-13: order-violation rejected at manifest mint ──
    [Fact]
    public void G_PCDU_AIM_EV_13_order_violation_rejected()
    {
        if (!Active) return;
        var bindings = Enumerable.Range(1, 12).Select(i =>
            AimClaimEvidenceBindingSigner.MintBinding(
                claimId: i, claimTitle: $"c{i}",
                substrateRelativePath: "", falsifyingGateTestName: "",
                status: AimClaimEvidenceBinding.StatusStage2,
                d: D, eExp: E, n: N)).ToList();
        // Swap slots 0 and 1.
        (bindings[0], bindings[1]) = (bindings[1], bindings[0]);
        var act = () => AimClaimEvidenceBindingSigner.MintManifest(bindings, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*binding-order-violation*",
                        Reason("order-not-pinned"));
    }

    // ─── G-PCDU-AIM-EV-14: canonical manifest expected-shipped-floor ──
    [Fact]
    public void G_PCDU_AIM_EV_14_shipped_floor()
    {
        if (!Active) return;
        var m = CanonicalAimClaimEvidenceManifest.Mint(D, E, N);
        // Honest floor: at least 10 of 12 claims at substrate-shipped tier today
        // (matches AimLedgerBundle.DeployGateThreshold semantics).
        m.SubstrateShippedCount.Should().BeGreaterOrEqualTo(
            AimLedgerBundle.DeployGateThreshold,
            Reason($"shipped-floor-violated:{m.SubstrateShippedCount}/12"));
    }

    // ─── G-PCDU-AIM-EV-15: all 12 bindings now substrate-shipped ────
    [Fact]
    public void G_PCDU_AIM_EV_15_all_twelve_shipped()
    {
        if (!Active) return;
        var m = CanonicalAimClaimEvidenceManifest.Mint(D, E, N);
        m.SubstrateShippedCount.Should().Be(12,
            Reason($"not-all-twelve-shipped:{m.SubstrateShippedCount}/12"));
        m.SubstratePendingCount.Should().Be(0, Reason("substrate-only-leak"));
        m.Stage2DeferredCount.Should().Be(0,   Reason("stage-2-leak"));
    }
}
