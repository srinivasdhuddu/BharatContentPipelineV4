using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace SharedLibrary.Messaging.Idempotency;

/// <summary>
/// Default implementation: Redis SETNX with TTL.  Atomic, in-memory-fast, durable enough
/// for the 7-day window mandated by ADR-0006.
/// </summary>
public sealed class RedisProcessedMessageStore : IProcessedMessageStore
{
    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisProcessedMessageStore> _logger;

    public RedisProcessedMessageStore(IConnectionMultiplexer redis, ILogger<RedisProcessedMessageStore> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    public async Task<bool> TryMarkProcessedAsync(Guid messageId, string consumer, TimeSpan ttl, CancellationToken ct)
    {
        var key = $"idem:{consumer}:{messageId:N}";
        var db = _redis.GetDatabase();
        // SET key value NX EX ttl  → returns true if first writer.
        var ok = await db.StringSetAsync(key, DateTime.UtcNow.ToString("O"), ttl, When.NotExists);
        if (!ok)
        {
            _logger.LogDebug("Idempotency hit — skipping duplicate {MessageId} for {Consumer}", messageId, consumer);
        }
        return ok;
    }
}
