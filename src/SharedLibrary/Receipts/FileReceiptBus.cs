using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.Receipts;

/// <summary>
/// RCOS-L1 — File-backed receipt bus (Ns <c>cinema.rcos.receipts.file</c>).
/// Persists each signed envelope as <c>{RootDir}/{JobId}/{Schema}/{Hash}.json</c>.
/// Idempotent: re-publishing the same (JobId, Schema, Hash) is a byte-equal overwrite.
/// </summary>
public sealed class FileReceiptBus : IReceiptBus
{
    private const string Ns = "cinema.rcos.receipts.file";
    private readonly string _rootDir;
    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public FileReceiptBus(string rootDir)
    {
        if (string.IsNullOrWhiteSpace(rootDir)) throw new ArgumentException(Ns + ":rootdir-empty", nameof(rootDir));
        _rootDir = rootDir;
    }

    public string RootDir => _rootDir;

    public async Task PublishAsync(ReceiptEnvelope envelope, CancellationToken ct = default)
    {
        if (envelope is null) throw new ArgumentNullException(nameof(envelope), Ns + ":envelope-null");
        if (string.IsNullOrEmpty(envelope.JobId)) throw new ArgumentException(Ns + ":job-id-empty", nameof(envelope));
        if (string.IsNullOrEmpty(envelope.Schema)) throw new ArgumentException(Ns + ":schema-empty", nameof(envelope));
        if (string.IsNullOrEmpty(envelope.Hash)) throw new ArgumentException(Ns + ":hash-empty", nameof(envelope));
        if (string.IsNullOrEmpty(envelope.SignatureHex)) throw new ArgumentException(Ns + ":signature-empty", nameof(envelope));

        string jobDir = Path.Combine(_rootDir, Sanitize(envelope.JobId), Sanitize(envelope.Schema));
        Directory.CreateDirectory(jobDir);
        string path = Path.Combine(jobDir, Sanitize(envelope.Hash) + ".json");

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(envelope, WriteOpts);
        // Atomic-ish write: temp + replace, so concurrent readers never see a partial file.
        string tmp = path + ".tmp";
        await File.WriteAllBytesAsync(tmp, bytes, ct).ConfigureAwait(false);
        if (File.Exists(path)) File.Delete(path);
        File.Move(tmp, path);
    }

    public Task<ImmutableArray<ReceiptEnvelope>> ListAsync(string jobId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(jobId))
            throw new ArgumentException(Ns + ":job-id-empty", nameof(jobId));

        string jobDir = Path.Combine(_rootDir, Sanitize(jobId));
        if (!Directory.Exists(jobDir)) return Task.FromResult(ImmutableArray<ReceiptEnvelope>.Empty);

        var items = new List<ReceiptEnvelope>();
        foreach (var file in Directory.EnumerateFiles(jobDir, "*.json", SearchOption.AllDirectories))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                byte[] bytes = File.ReadAllBytes(file);
                var env = JsonSerializer.Deserialize<ReceiptEnvelope>(bytes, WriteOpts);
                if (env is not null) items.Add(env);
            }
            catch (JsonException)
            {
                // Skip malformed sidecars rather than failing the whole list. Ns reason-trace upstream.
                continue;
            }
        }
        // Canonical order: Schema asc (ordinal), then Hash asc.
        items.Sort((a, b) =>
        {
            int s = string.CompareOrdinal(a.Schema, b.Schema);
            if (s != 0) return s;
            return string.CompareOrdinal(a.Hash, b.Hash);
        });
        return Task.FromResult(items.ToImmutableArray());
    }

    // Path-component sanitiser: receipts are content-addressed so legitimate
    // hash values are already hex; we only need to neutralise pathological
    // characters from schema strings (dots are fine — they map to folders we
    // explicitly DO want flat — Path.Combine handles the join).
    private static string Sanitize(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (c == Path.DirectorySeparatorChar || c == Path.AltDirectorySeparatorChar
                || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|')
            {
                sb.Append('_');
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }
}
