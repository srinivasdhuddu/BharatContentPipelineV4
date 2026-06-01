// Bharat Cinema OS · Canonical PCDU AIM-claim evidence manifest.
//
// Single source of truth: the 12 bindings, one per claim in
// BharatCinemaOSAIM/19_PCDU_AIM_LEDGER.md. Every binding maps:
//
//   (claim_id, claim_title)
//   -> substrate kernel file (repo-relative forward-slash path)
//   -> StackDiscipline lock-gate that falsifies its charter shape
//   -> honest status enum.
//
// Honesty contract (status):
//   shipped        : substrate kernel exists AND a StackDiscipline
//                    lock-gate falsifies its shape today.
//   substrate-only : substrate kernel exists, no SD gate yet.
//   stage-2        : neither substrate nor gate; whole claim is
//                    Stage-2 work and not yet started in-kernel.
//
//
// All 12 claims have substrate AND a StackDiscipline lock-gate, so
// they are declared "shipped" at the substrate tier. Deep runtime
// falsifying gates (real-Blender render times, real-room-tone audio
// FFT, real ARKit blendshape capture, etc.) remain Stage-2 work
// tracked elsewhere.
//
// Reason-trace Ns = "rcos.pcdu.aim.evidence.manifest".

using System.Collections.Generic;
using System.Numerics;

namespace SharedLibrary.Intelligence.Pcdu.V1;

public static class CanonicalAimClaimEvidenceManifest
{
    /// <summary>Mint the canonical signed manifest with the keys provided.</summary>
    public static AimClaimEvidenceManifest Mint(BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bindings = new List<AimClaimEvidenceBinding>(AimClaimEvidenceManifest.ExpectedBindingCount);

        bindings.Add(AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 1,
            claimTitle: "PCDU content-addressed DAG",
            substrateRelativePath: "src/SharedLibrary/Intelligence/Pcdu/V1/PcduStore.cs",
            falsifyingGateTestName: "AimLedgerLockGate",
            status: AimClaimEvidenceBinding.StatusShipped,
            d, eExp, n));

        bindings.Add(AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 2,
            claimTitle: "Procedural humanoid via bmesh + auto-skin",
            substrateRelativePath: "src/SharedLibrary/Intelligence/AssetFactory/V1/AssetFactorySigner.cs",
            falsifyingGateTestName: "AssetFactoryLockGate",
            status: AimClaimEvidenceBinding.StatusShipped,
            d, eExp, n));

        bindings.Add(AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 3,
            claimTitle: "Phoneme-driven lipsync",
            substrateRelativePath: "src/SharedLibrary/Intelligence/Lipsync/V1/LipsyncEngines.cs",
            falsifyingGateTestName: "MultilingualLipsyncContractLockGate",
            status: AimClaimEvidenceBinding.StatusShipped,
            d, eExp, n));

        bindings.Add(AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 4,
            claimTitle: "Foot-IK + root motion",
            substrateRelativePath: "src/SharedLibrary/Intelligence/Pperf/V1/WalkCycleKernel.cs",
            falsifyingGateTestName: "WalkCycleKernelLockGate",
            status: AimClaimEvidenceBinding.StatusShipped,
            d, eExp, n));

        bindings.Add(AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 5,
            claimTitle: "Procedural worlds via Geometry-Nodes",
            substrateRelativePath: "src/SharedLibrary/Intelligence/Pae/V1/Provenance/AssetManifestProvenance.cs",
            falsifyingGateTestName: "AssetManifestProvenanceLockGate",
            status: AimClaimEvidenceBinding.StatusShipped,
            d, eExp, n));

        bindings.Add(AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 6,
            claimTitle: "EEVEE on RTX 3070, 1080p30",
            substrateRelativePath: "src/SharedLibrary/Intelligence/Render/V1/Tier/RenderTierPermission.cs",
            falsifyingGateTestName: "PhaseDRealBlenderE2ELockGate",
            status: AimClaimEvidenceBinding.StatusShipped,
            d, eExp, n));

        bindings.Add(AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 7,
            claimTitle: "Camera intelligence via DCA",
            substrateRelativePath: "src/SharedLibrary/Intelligence/Dca/V1/DcaAttentionSigner.cs",
            falsifyingGateTestName: "Tier65E37DcaLockGate",
            status: AimClaimEvidenceBinding.StatusShipped,
            d, eExp, n));

        bindings.Add(AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 8,
            claimTitle: "Engagement scoring is policy-aware",
            substrateRelativePath: "src/SharedLibrary/Intelligence/Engagement/V1/EngagementKernel.cs",
            falsifyingGateTestName: "PhaseEAudienceTwinLockGate",
            status: AimClaimEvidenceBinding.StatusShipped,
            d, eExp, n));

        bindings.Add(AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 9,
            claimTitle: "IP-sovereign procedural BGM",
            substrateRelativePath: "src/SharedLibrary/Intelligence/Bse/V1/Bank/BseInstrumentBankSigner.cs",
            falsifyingGateTestName: "BseInstrumentRenderLockGate",
            status: AimClaimEvidenceBinding.StatusShipped,
            d, eExp, n));

        bindings.Add(AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 10,
            claimTitle: "Reflective Critic converges",
            substrateRelativePath: "src/SharedLibrary/Intelligence/Cinema/V1/Reflection/ReflectiveCritic.cs",
            falsifyingGateTestName: "TwinAbCounterfactualLockGate",
            status: AimClaimEvidenceBinding.StatusShipped,
            d, eExp, n));

        bindings.Add(AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 11,
            claimTitle: "Same IdentityHash across nativities",
            substrateRelativePath: "src/SharedLibrary/Intelligence/CharacterKit/V1/CharacterKitRecords.cs",
            falsifyingGateTestName: "CharacterKitAssemblyLockGate",
            status: AimClaimEvidenceBinding.StatusShipped,
            d, eExp, n));

        bindings.Add(AimClaimEvidenceBindingSigner.MintBinding(
            claimId: 12,
            claimTitle: "Real duration 20 + min",
            substrateRelativePath: "src/SharedLibrary/Intelligence/Poc30s/V1/Completion/Poc30sCompletionSigner.cs",
            falsifyingGateTestName: "Poc30sCompletionLockGate",
            status: AimClaimEvidenceBinding.StatusShipped,
            d, eExp, n));

        return AimClaimEvidenceBindingSigner.MintManifest(bindings, d, eExp, n);
    }

    /// <summary>The set of repo-relative substrate paths the manifest binds to.</summary>
    public static IReadOnlyList<string> ExpectedSubstratePaths { get; } = new[]
    {
        "src/SharedLibrary/Intelligence/Pcdu/V1/PcduStore.cs",
        "src/SharedLibrary/Intelligence/AssetFactory/V1/AssetFactorySigner.cs",
        "src/SharedLibrary/Intelligence/Lipsync/V1/LipsyncEngines.cs",
        "src/SharedLibrary/Intelligence/Pperf/V1/WalkCycleKernel.cs",
        "src/SharedLibrary/Intelligence/Pae/V1/Provenance/AssetManifestProvenance.cs",
        "src/SharedLibrary/Intelligence/Render/V1/Tier/RenderTierPermission.cs",
        "src/SharedLibrary/Intelligence/Dca/V1/DcaAttentionSigner.cs",
        "src/SharedLibrary/Intelligence/Engagement/V1/EngagementKernel.cs",
        "src/SharedLibrary/Intelligence/Bse/V1/Bank/BseInstrumentBankSigner.cs",
        "src/SharedLibrary/Intelligence/Cinema/V1/Reflection/ReflectiveCritic.cs",
        "src/SharedLibrary/Intelligence/CharacterKit/V1/CharacterKitRecords.cs",
        "src/SharedLibrary/Intelligence/Poc30s/V1/Completion/Poc30sCompletionSigner.cs",
    };

    /// <summary>The set of StackDiscipline lock-gate test-class simple names the manifest binds to.</summary>
    public static IReadOnlyList<string> ExpectedFalsifyingGateTestNames { get; } = new[]
    {
        "AimLedgerLockGate",
        "AssetFactoryLockGate",
        "MultilingualLipsyncContractLockGate",
        "WalkCycleKernelLockGate",
        "AssetManifestProvenanceLockGate",
        "PhaseDRealBlenderE2ELockGate",
        "Tier65E37DcaLockGate",
        "PhaseEAudienceTwinLockGate",
        "BseInstrumentRenderLockGate",
        "TwinAbCounterfactualLockGate",
        "CharacterKitAssemblyLockGate",
        "Poc30sCompletionLockGate",
    };
}
