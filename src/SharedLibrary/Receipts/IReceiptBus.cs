using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.Receipts;

/// <summary>
/// RCOS-L1 — Receipt Bus port (Ns <c>cinema.rcos.receipts</c>).
/// Single emit + list contract for every signed receipt produced by a
/// live job. Implementations persist canonical-JSON + signature into a
/// content-addressed store; the orchestrator's stage executors and any
/// of the 13 orphan sealed signers (E12, E23..E32, E49, E50, E27) can
/// publish through this single seam.
/// </summary>
public interface IReceiptBus
{
    /// <summary>Persist one signed receipt envelope. Implementations MUST be idempotent on (JobId, Schema, Hash).</summary>
    Task PublishAsync(ReceiptEnvelope envelope, CancellationToken ct = default);

    /// <summary>Return all receipts for <paramref name="jobId"/> in canonical order: (Schema asc, Hash asc).</summary>
    Task<ImmutableArray<ReceiptEnvelope>> ListAsync(string jobId, CancellationToken ct = default);
}
