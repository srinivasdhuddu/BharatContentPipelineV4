// Bharat Cinema OS · Tier 2.3 · PCDU AIM-ledger bundle (signed master).
//
// Bundles the twelve AimClaimReceipts into a single signed master
// record carrying the go/no-go gate (passing-count >= 10).
//
// Schema = "rcos.pcdu.aim.ledger.v1".

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Pcdu.V1;

/// <summary>
/// Twelve-claim signed bundle. MasterHashBlake2b is Blake2b-256 over the
/// canonical JSON of the bundle with MasterHashBlake2b + SignatureHex
/// stripped, mirroring every other Cinema-OS signer (NES pattern).
/// </summary>
public sealed record AimLedgerBundle(
    string Schema,
    IReadOnlyList<AimClaimReceipt> Claims,
    int    PassingCount,
    int    FailingCount,
    int    PendingCount,
    bool   DeployGatePass,        // PassingCount >= 10
    string MasterHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag        = "rcos.pcdu.aim.ledger.v1";
    public const int    ExpectedClaimCount = 12;
    public const int    DeployGateThreshold = 10;
}
