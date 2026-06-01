using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace SharedLibrary.Messaging.Idempotency;

/// <summary>
/// SQL fallback for the idempotency store.  Used when Redis is unavailable / not configured.
/// Table <c>idem.ProcessedMessages</c> (PK = <c>(Consumer, MessageId)</c>).
/// First-write wins via PK collision → caller treats unique-violation as "duplicate".
/// </summary>
public sealed class SqlProcessedMessageStore : IProcessedMessageStore
{
    private readonly string _connectionString;
    private readonly ILogger<SqlProcessedMessageStore> _logger;

    public SqlProcessedMessageStore(string connectionString, ILogger<SqlProcessedMessageStore> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    public async Task<bool> TryMarkProcessedAsync(Guid messageId, string consumer, TimeSpan ttl, CancellationToken ct)
    {
        const string sql = @"
IF NOT EXISTS (SELECT 1 FROM idem.ProcessedMessages WHERE Consumer = @c AND MessageId = @m)
BEGIN
    INSERT INTO idem.ProcessedMessages (Consumer, MessageId, ProcessedAtUtc, ExpiresAtUtc)
    VALUES (@c, @m, SYSUTCDATETIME(), DATEADD(SECOND, @ttl, SYSUTCDATETIME()));
    SELECT 1;
END
ELSE
    SELECT 0;";
        try
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync(ct);
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@c", consumer);
            cmd.Parameters.AddWithValue("@m", messageId);
            cmd.Parameters.AddWithValue("@ttl", (int)ttl.TotalSeconds);
            var result = (int?)await cmd.ExecuteScalarAsync(ct) ?? 0;
            return result == 1;
        }
        catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
        {
            // PK / unique-key collision → duplicate.
            _logger.LogDebug("Idempotency PK collision (duplicate) {MessageId} {Consumer}", messageId, consumer);
            return false;
        }
    }
}
