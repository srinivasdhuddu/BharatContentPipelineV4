// Bharat Cinema OS · N15 sub-step N15.3 · DwAppendOnlyLog.
//
// Append-only Merkle chain of signed DwMerkleEntry records. Two
// modes:
//   * In-memory only        (parameterless ctor)
//   * Disk-backed JSONL log (ctor(persistencePath)) — one
//     UTF-8 JSON object per line, opened in FileMode.Append with
//     FileShare.Read; flushed-through after every Append. Use
//     LoadFromFile(...) to replay + verify on startup.
//
// Disk format is intentionally line-delimited so partial-write
// crashes truncate only the tail entry; older entries remain
// chain-verifiable. No rewrites, no compaction (append-only).
//
// Reason-trace Ns = "cinema.dw.log".

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace SharedLibrary.Intelligence.Dw.V1.Log;

public sealed class DwAppendOnlyLog : IDisposable
{
    public const string Ns               = "cinema.dw.log";
    public static readonly string GenesisPrevHash = new string('0', 64);

    private readonly object              _gate    = new();
    private readonly List<DwMerkleEntry> _entries = new();
    private readonly string?             _persistencePath;
    private FileStream?                  _diskStream;
    private bool                         _disposed;

    public DwAppendOnlyLog() { }

    public DwAppendOnlyLog(string persistencePath)
    {
        if (string.IsNullOrWhiteSpace(persistencePath))
            throw new ArgumentException(Reason("persistence-path-empty"), nameof(persistencePath));
        _persistencePath = persistencePath;
        var dir = Path.GetDirectoryName(persistencePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        // Append-only stream; reader-shareable.
        _diskStream = new FileStream(
            persistencePath,
            FileMode.Append,
            FileAccess.Write,
            FileShare.ReadWrite,
            bufferSize: 4096,
            FileOptions.WriteThrough);
    }

    public string? PersistencePath => _persistencePath;

    public int Count
    {
        get { lock (_gate) return _entries.Count; }
    }

    public IReadOnlyList<DwMerkleEntry> Entries
    {
        get
        {
            lock (_gate)
                return _entries.ToArray();
        }
    }

    public void Append(DwMerkleEntry signedEntry)
    {
        ArgumentNullException.ThrowIfNull(signedEntry);
        if (string.IsNullOrEmpty(signedEntry.EntryHashBlake2b) || string.IsNullOrEmpty(signedEntry.SignatureHex))
            throw new InvalidOperationException(Reason("entry-unsigned"));

        lock (_gate)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(DwAppendOnlyLog));

            if (_entries.Count == 0)
            {
                if (!string.Equals(signedEntry.PrevEntryHashBlake2b, GenesisPrevHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(Reason("genesis-prev-hash-mismatch"));
            }
            else
            {
                var last = _entries[^1];
                if (!string.Equals(signedEntry.PrevEntryHashBlake2b, last.EntryHashBlake2b, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(Reason("prev-entry-hash-mismatch"));
                if (signedEntry.LogicalTimestamp <= last.LogicalTimestamp)
                    throw new InvalidOperationException(Reason("logical-timestamp-non-monotonic"));
            }
            _entries.Add(signedEntry);

            if (_diskStream is not null)
            {
                var line = JsonSerializer.SerializeToUtf8Bytes(signedEntry, JsonOpts);
                _diskStream.Write(line, 0, line.Length);
                _diskStream.WriteByte((byte)'\n');
                _diskStream.Flush(flushToDisk: true);
            }
        }
    }

    public static DwAppendOnlyLog LoadFromFile(string path, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException(Reason("persistence-path-empty"), nameof(path));

        // Read first, THEN open the writer — avoids cross-handle sharing
        // contention on Windows. If file does not exist, return a fresh
        // (empty) disk-backed log.
        var replayed = new List<DwMerkleEntry>();
        if (File.Exists(path))
        {
            string?         prevHash = GenesisPrevHash;
            long            prevTs   = long.MinValue;
            int             lineNum  = 0;
            using var       reader   = new StreamReader(
                new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete),
                Encoding.UTF8);
            string?         raw;
            while ((raw = reader.ReadLine()) is not null)
            {
                lineNum++;
                if (string.IsNullOrWhiteSpace(raw)) continue;
                DwMerkleEntry? entry;
                try
                {
                    entry = JsonSerializer.Deserialize<DwMerkleEntry>(raw, JsonOpts);
                }
                catch (JsonException)
                {
                    // Tail-partial line from a crash; stop replay here.
                    // Charter Rule 12: honest log truncation, no silent
                    // fix-up. The append writer will start writing after
                    // this partial line so downstream readers must treat
                    // the persisted file as best-effort, the in-memory
                    // chain as authoritative.
                    break;
                }
                if (entry is null) break;
                if (!DwMerkleEntrySigner.Verify(entry, eExp, n))
                    throw new InvalidOperationException(Reason($"replay-verify-failed:line={lineNum}"));
                if (!string.Equals(entry.PrevEntryHashBlake2b, prevHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(Reason($"replay-prev-hash-mismatch:line={lineNum}"));
                if (entry.LogicalTimestamp <= prevTs && prevTs != long.MinValue)
                    throw new InvalidOperationException(Reason($"replay-timestamp-non-monotonic:line={lineNum}"));
                replayed.Add(entry);
                prevHash = entry.EntryHashBlake2b;
                prevTs   = entry.LogicalTimestamp;
            }
        }

        var log = new DwAppendOnlyLog(path);
        lock (log._gate)
            log._entries.AddRange(replayed);
        return log;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            try { _diskStream?.Flush(flushToDisk: true); } catch { }
            _diskStream?.Dispose();
            _diskStream = null;
        }
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented        = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy  = null,
    };

    public bool VerifyChain(BigInteger eExp, BigInteger n)
        => VerifyEntriesChain(Entries, eExp, n);

    public static bool VerifyEntriesChain(IReadOnlyList<DwMerkleEntry> entries, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count == 0) return true;

        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry is null) return false;
            if (!DwMerkleEntrySigner.Verify(entry, eExp, n)) return false;

            if (i == 0)
            {
                if (!string.Equals(entry.PrevEntryHashBlake2b, GenesisPrevHash, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            else
            {
                var prev = entries[i - 1];
                if (!string.Equals(entry.PrevEntryHashBlake2b, prev.EntryHashBlake2b, StringComparison.OrdinalIgnoreCase))
                    return false;
                if (entry.LogicalTimestamp <= prev.LogicalTimestamp)
                    return false;
            }
        }
        return true;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
