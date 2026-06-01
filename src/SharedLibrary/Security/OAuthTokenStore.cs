namespace SharedLibrary.Security;

/// <summary>
/// SEC.4 — Persistent token store contract for OAuth refresh-token rotation.
/// Implementations: <c>InMemoryTokenStore</c> (dev / unit tests) + a future
/// <c>KeyVaultTokenStore</c> (DEPLOY) that reads/writes
/// <c>youtube-token-{channelId}</c> secrets in Azure Key Vault.
///
/// Tokens MUST never appear in logs — callers should pass the value through
/// <see cref="SharedLibrary.Diagnostics.PiiRedaction.Redact"/> before any
/// structured-log call.
/// </summary>
public interface IOAuthTokenStore
{
    Task<OAuthTokenRecord?> GetAsync(string scope, string subjectId, CancellationToken ct = default);
    Task SaveAsync(OAuthTokenRecord record, CancellationToken ct = default);
    Task DeleteAsync(string scope, string subjectId, CancellationToken ct = default);
}

public sealed record OAuthTokenRecord(
    string Scope,                  // e.g. "youtube"
    string SubjectId,              // e.g. channelId
    string AccessToken,
    string RefreshToken,
    DateTimeOffset ExpiresAtUtc,
    string? IdToken = null);

/// <summary>Dev-only in-memory implementation.  Production uses Key Vault.</summary>
public sealed class InMemoryOAuthTokenStore : IOAuthTokenStore
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<(string, string), OAuthTokenRecord> _store
        = new();

    public Task<OAuthTokenRecord?> GetAsync(string scope, string subjectId, CancellationToken ct = default)
        => Task.FromResult(_store.TryGetValue((scope, subjectId), out var r) ? r : null);

    public Task SaveAsync(OAuthTokenRecord record, CancellationToken ct = default)
    {
        _store[(record.Scope, record.SubjectId)] = record;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string scope, string subjectId, CancellationToken ct = default)
    {
        _store.TryRemove((scope, subjectId), out _);
        return Task.CompletedTask;
    }
}
