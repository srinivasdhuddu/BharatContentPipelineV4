// Bharat Cinema OS · Canonical master substrate ledger factory.
//
// Pins the four major signed substrate manifests into one master
// signed ledger:
//
//   slot 1 : AimLedgerBundle              (Tier 2.3 PCDU 12-claim ledger)
//   slot 2 : AimClaimEvidenceManifest     (per-claim evidence binder)
//   slot 3 : BeCoverageManifest           (BE-1..BE-22 coverage receipt)
//   slot 4 : MemoryCoverageReceipt        (vow-5 mandatory-files receipt)
//
// Each child manifest is passed in already-signed; this factory only
// pins (schemaTag, masterHash, signature) per slot and signs the
// resulting master ledger. Adding a 5th substrate later is a 1-line
// change to MasterSubstrateLedger.ExpectedEntryCount and one new
// MintEntry call here (additive per Law 15; existing slots
// preserve byte-identical ordering).
//
// Reason-trace Ns = "rcos.master.substrate.ledger".

using System.Collections.Generic;
using System.Numerics;
using SharedLibrary.Intelligence.BrotherMemoryVow.V1;
using SharedLibrary.Intelligence.Pcdu.V1;
using SharedLibrary.Intelligence.Roadmap.V1;
using SharedLibrary.Intelligence.Stack.BeCoverage.V1;

namespace SharedLibrary.Intelligence.MasterSubstrate.V1;

public static class CanonicalMasterSubstrateLedger
{
    /// <summary>
    /// Mint the master ledger from four already-minted child manifests.
    /// </summary>
    public static MasterSubstrateLedger MintFromManifests(
        AimLedgerBundle           aimLedger,
        AimClaimEvidenceManifest  aimEvidence,
        BeCoverageManifest        beCoverage,
        MemoryCoverageReceipt     memoryCoverage,
        RoadmapTriggerManifest    roadmapTriggers,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        var entries = new List<MasterSubstrateEntry>(MasterSubstrateLedger.ExpectedEntryCount);

        entries.Add(MasterSubstrateLedgerSigner.MintEntry(
            orderIndex: 1,
            childManifestName: "AimLedgerBundle",
            childSchemaTag:    AimLedgerBundle.SchemaTag,
            childMasterHashBlake2b: aimLedger.MasterHashBlake2b,
            childSignatureHex:      aimLedger.SignatureHex,
            d, eExp, n));

        entries.Add(MasterSubstrateLedgerSigner.MintEntry(
            orderIndex: 2,
            childManifestName: "AimClaimEvidenceManifest",
            childSchemaTag:    AimClaimEvidenceManifest.SchemaTag,
            childMasterHashBlake2b: aimEvidence.ManifestHashBlake2b,
            childSignatureHex:      aimEvidence.SignatureHex,
            d, eExp, n));

        entries.Add(MasterSubstrateLedgerSigner.MintEntry(
            orderIndex: 3,
            childManifestName: "BeCoverageManifest",
            childSchemaTag:    BeCoverageManifest.SchemaTag,
            childMasterHashBlake2b: beCoverage.ManifestHashBlake2b,
            childSignatureHex:      beCoverage.SignatureHex,
            d, eExp, n));

        entries.Add(MasterSubstrateLedgerSigner.MintEntry(
            orderIndex: 4,
            childManifestName: "MemoryCoverageReceipt",
            childSchemaTag:    MemoryCoverageReceipt.SchemaTag,
            childMasterHashBlake2b: memoryCoverage.ReceiptHashBlake2b,
            childSignatureHex:      memoryCoverage.SignatureHex,
            d, eExp, n));

        entries.Add(MasterSubstrateLedgerSigner.MintEntry(
            orderIndex: 5,
            childManifestName: "RoadmapTriggerManifest",
            childSchemaTag:    RoadmapTriggerManifest.SchemaTag,
            childMasterHashBlake2b: roadmapTriggers.ManifestHashBlake2b,
            childSignatureHex:      roadmapTriggers.SignatureHex,
            d, eExp, n));

        return MasterSubstrateLedgerSigner.MintLedger(entries, d, eExp, n);
    }

    /// <summary>The ordered list of child schema tags this master ledger pins.</summary>
    public static IReadOnlyList<string> ExpectedChildSchemaTags { get; } = new[]
    {
        AimLedgerBundle.SchemaTag,
        AimClaimEvidenceManifest.SchemaTag,
        BeCoverageManifest.SchemaTag,
        MemoryCoverageReceipt.SchemaTag,
        RoadmapTriggerManifest.SchemaTag,
    };

    /// <summary>The ordered list of child manifest display names.</summary>
    public static IReadOnlyList<string> ExpectedChildManifestNames { get; } = new[]
    {
        "AimLedgerBundle",
        "AimClaimEvidenceManifest",
        "BeCoverageManifest",
        "MemoryCoverageReceipt",
        "RoadmapTriggerManifest",
    };
}
