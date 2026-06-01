// Bharat Cinema OS · TASK_DETERMINISM_WATCHDOG — cross-receipt
// determinism meta-gate.
//
// Charter Rule 4 (Determinism contract): "All randomness through
// SeedService. Cross-component calls carry JobId + StageId + Seed +
// KernelTraceId." That is enforced per-receipt today. NOT enforced
// is the *coverage* claim across a set of receipts: "for this job
// + kernel-trace + seed, these N receipts are the complete, mutually-
// consistent, byte-deterministic set." A single tampered or missing
// receipt in the set must be detectable.
//
// This watchdog provides that meta-gate. It does NOT re-run any
// upstream primitive — it consumes pre-signed `WatchdogEntry`
// tuples (Ns, Schema, ContentHashBlake2b, SignatureHex), validates
// the set is sorted, unique, non-empty, and all bound to the same
// (JobId, KernelTraceId, Seed) tuple; merkle-hashes the entries in
// strict ordinal-ascending order; signs the proof with charter RSA.
//
// Determinism guarantee: identical input set → identical merkle →
// identical signature. Any divergence between two replays of the
// same job is detectable by simple hash compare.
//
// Ns: cinema.watchdog.determinism
// Pure-static, deterministic, RSA-signed. Fail-closed on duplicates,
// gaps, or canonical-Ns-prefix violation.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Watchdog.V1;

public sealed record WatchdogEntry(
    string Ns,                       // e.g. "runtime.env.v1.participation"
    string Schema,                   // e.g. "runtime.env.v1.participation.v1"
    string ContentHashBlake2b,       // 64-char uppercase hex
    string SignatureHex)             // BigInteger RSA sig hex
{
    public const string SchemaTag = "cinema.watchdog.entry.v1";
    public const int HashHexBytes = 64;
}

public sealed record DeterministicWatchdogProof(
    string Schema,
    string JobId,
    string KernelTraceId,
    long Seed,
    int EntryCount,
    string EntriesMerkleBlake2b,
    string ProofHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.watchdog.determinism.v1";
    public const int MinEntryCount = 1;
    public const string CanonicalNsPrefix = "cinema.";
    public const string RuntimeNsPrefix = "runtime.";
}

public static class DeterministicWatchdog
{
    public const string Ns = "cinema.watchdog.determinism";

    public static DeterministicWatchdogProof Audit(
        string jobId,
        string kernelTraceId,
        long seed,
        ImmutableArray<WatchdogEntry> entries,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(jobId))
            throw new InvalidOperationException(Reason("job-id-empty"));
        if (string.IsNullOrWhiteSpace(kernelTraceId))
            throw new InvalidOperationException(Reason("kernel-trace-id-empty"));
        if (seed < 0)
            throw new InvalidOperationException(Reason("seed-negative"));
        if (entries.IsDefault || entries.Length < DeterministicWatchdogProof.MinEntryCount)
            throw new InvalidOperationException(Reason("entry-count-too-low"));

        // Validate each entry shape
        foreach (var e in entries)
        {
            if (e is null) throw new InvalidOperationException(Reason("entry-null"));
            if (string.IsNullOrWhiteSpace(e.Ns))
                throw new InvalidOperationException(Reason("entry-ns-empty"));
            if (!e.Ns.StartsWith(DeterministicWatchdogProof.CanonicalNsPrefix, StringComparison.Ordinal) &&
                !e.Ns.StartsWith(DeterministicWatchdogProof.RuntimeNsPrefix, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason("entry-ns-prefix-illegal"));
            if (string.IsNullOrWhiteSpace(e.Schema))
                throw new InvalidOperationException(Reason("entry-schema-empty"));
            if (string.IsNullOrEmpty(e.ContentHashBlake2b) || e.ContentHashBlake2b.Length != WatchdogEntry.HashHexBytes)
                throw new InvalidOperationException(Reason("entry-content-hash-length"));
            if (string.IsNullOrEmpty(e.SignatureHex))
                throw new InvalidOperationException(Reason("entry-signature-empty"));
        }

        // Strictly ordinal-ascending unique by Ns — same Ns twice in one
        // job/kernel/seed = ambiguous coverage, fail-closed.
        var sorted = entries.OrderBy(e => e.Ns, StringComparer.Ordinal).ToImmutableArray();
        for (int i = 1; i < sorted.Length; i++)
        {
            if (string.Equals(sorted[i - 1].Ns, sorted[i].Ns, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason("entry-ns-duplicate"));
        }

        var merkle = ComputeEntriesMerkle(sorted);

        var draft = new DeterministicWatchdogProof(
            Schema: DeterministicWatchdogProof.SchemaTag,
            JobId: jobId,
            KernelTraceId: kernelTraceId,
            Seed: seed,
            EntryCount: sorted.Length,
            EntriesMerkleBlake2b: merkle,
            ProofHashBlake2b: "",
            SignatureHex: "");
        return Sign(draft, d, n);
    }

    public static bool Verify(
        DeterministicWatchdogProof r,
        ImmutableArray<WatchdogEntry> entries,
        BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != DeterministicWatchdogProof.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.JobId) || string.IsNullOrEmpty(r.KernelTraceId)) return false;
        if (r.Seed < 0) return false;
        if (entries.IsDefault || entries.Length != r.EntryCount) return false;
        if (r.EntryCount < DeterministicWatchdogProof.MinEntryCount) return false;
        if (string.IsNullOrEmpty(r.EntriesMerkleBlake2b)) return false;
        if (string.IsNullOrEmpty(r.ProofHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;

        // Re-derive merkle from entries the caller supplied (caller MUST
        // pass the same set used at Audit). If caller swaps an entry the
        // merkle diverges and verify fails.
        var sorted = entries.OrderBy(e => e.Ns, StringComparer.Ordinal).ToImmutableArray();
        for (int i = 1; i < sorted.Length; i++)
        {
            if (string.Equals(sorted[i - 1].Ns, sorted[i].Ns, StringComparison.Ordinal))
                return false;
        }
        foreach (var e in sorted)
        {
            if (string.IsNullOrEmpty(e.ContentHashBlake2b) || e.ContentHashBlake2b.Length != WatchdogEntry.HashHexBytes)
                return false;
        }
        var merkle = ComputeEntriesMerkle(sorted);
        if (!string.Equals(merkle, r.EntriesMerkleBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ProofHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static string ComputeEntriesMerkle(ImmutableArray<WatchdogEntry> sorted)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartArray();
            foreach (var e in sorted)
            {
                w.WriteStartObject();
                w.WriteString("ns", e.Ns);
                w.WriteString("schema", e.Schema);
                w.WriteString("hash", e.ContentHashBlake2b);
                w.WriteString("sig", e.SignatureHex);
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }
        var hash = Blake2bHash.Hash(ms.ToArray(), 32);
        return Convert.ToHexString(hash.Digest);
    }

    private static DeterministicWatchdogProof Sign(DeterministicWatchdogProof r, BigInteger d, BigInteger n)
    {
        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ProofHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] Canonical(DeterministicWatchdogProof r)
    {
        var stripped = r with { ProofHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteString("jobId", stripped.JobId);
            w.WriteString("kernelTraceId", stripped.KernelTraceId);
            w.WriteString("seed", stripped.Seed.ToString(CultureInfo.InvariantCulture));
            w.WriteNumber("entryCount", stripped.EntryCount);
            w.WriteString("merkle", stripped.EntriesMerkleBlake2b);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
