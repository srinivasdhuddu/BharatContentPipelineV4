using System;

namespace SharedLibrary.Receipts;

/// <summary>
/// RCOS-L1 — Receipt Bus envelope (Ns <c>cinema.rcos.receipts.envelope</c>).
/// Canonical wire format for a signed receipt as it lands on disk and as it
/// is replayed back through <see cref="IReceiptBus"/>.
///
/// The envelope is itself unsigned — the inner <see cref="CanonicalJson"/>
/// payload carries its own ContentHashBlake2b + SignatureHex per the
/// charter (RecipeSigner-pattern, Blake2b-256 + textbook RSA, charter rule #9).
/// The envelope just records WHAT was signed, BY WHOM (JobId), and WHERE
/// it lives in the on-disk fan-out (<c>infra/receipts/{JobId}/{Schema}/{Hash}.json</c>).
/// </summary>
public sealed record ReceiptEnvelope(
    string Schema,
    string JobId,
    string Hash,
    string SignatureHex,
    string SignedAtUtcIso,
    string CanonicalJson);
