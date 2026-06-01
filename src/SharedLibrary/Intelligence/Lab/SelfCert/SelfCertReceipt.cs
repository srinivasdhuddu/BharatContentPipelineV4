// Bharat Cinema OS · Stage-1 Development · E0.5.S1 — Self-Cert
// signed receipt sealed record.
//
// Schema id: `cinema.selfcert.receipt.v1`.
//
// Charter rules honoured:
//   #6 sealed record, primary-ctor only.
//   #9 signed artefacts — ContentHashBlake2b + SignatureHex mirror
//      RecipeSigner exactly so cross-checking is one verifier code
//      path for the whole product.
//   #12 honest scope: a receipt is the only verdict Cinema OS asks
//                     the operator to trust. Operator-zero contract
//                     (charter §1 amendment, 2026-05-11): brother
//                     does NOT inspect mp4s mid-flight — he reads
//                     the signed receipts.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// Signed Self-Cert receipt — one per gated phase output.
///
/// Two receipts of the same JobId+StageId+Seed over the same mp4
/// bytes are byte-equal in canonical JSON and produce the same
/// signature under the same (D,N) private key.
///
/// Tamper of ANY field — including a single bit in PerAxis[k].Score
/// or in the Mp4Sha256Hex — invalidates the signature.
/// </summary>
public sealed record SelfCertReceipt(
    string Schema,
    string JobId,
    string StageId,
    long Seed,
    ImmutableArray<SelfCertVerdict> PerAxis,
    int RegenAttempts,
    string FinalVerdict,
    string Mp4Sha256Hex,
    string ContentHashBlake2b,
    string SignatureHex,
    string Reason)
{
    /// <summary>Canonical schema identifier — part of the signed bytes.</summary>
    public const string SchemaTag = "cinema.selfcert.receipt.v1";
}
