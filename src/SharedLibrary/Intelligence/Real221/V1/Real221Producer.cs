// RCOS-L7 (KAN-353) — Real 221 producer.
//
// Replaces the synthetic `RECEIPT-000..RECEIPT-220` strings used by
// E27 FinalAcceptanceBundleSigner unit tests with 221 hashes from
// REAL signed envelopes that round-tripped through the L1 IReceiptBus.
//
// Algorithm:
//   For each beatIndex i ∈ [0..220]:
//     1. Build + sign an ErseProposalBundle (E49) with
//        DeterministicErseProposer for (jobId, i, seedHash). Every
//        proposal is verified under the charter triple.
//     2. Wrap in a ReceiptEnvelope with canonical-camelCase JSON
//        identical to ErseController's bus envelope.
//     3. Publish via IReceiptBus.PublishAsync (real persistence — no
//        in-memory shortcut).
//   After all 221 publishes, ListAsync(jobId) returns exactly 221
//   envelopes; the producer reads them back, asserts canonical
//   schema + hash equality, and returns the 221 ordered hashes.
//
// Ns: cinema.rcos.real221
//
// This is the byte-deterministic L7 fixture used by the
// "Real-221" integration test + the `samples/kan-353/` artefact.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Intelligence.Erse.V1;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Receipts;

namespace SharedLibrary.Intelligence.Real221.V1;

public static class Real221Producer
{
    public const string Ns = "cinema.rcos.real221";

    /// <summary>Charter receipt count for E27 / L7.</summary>
    public const int CharterReceiptCount = 221;

    /// <summary>Fixed UTC stamp used for every envelope so re-runs are byte-equal.</summary>
    public const string FixedUtcIso = "2026-05-12T12:00:00Z";

    /// <summary>
    /// Drive the bus end-to-end and return 221 real signed-envelope
    /// content hashes in canonical (schema-asc, hash-asc) order.
    /// </summary>
    public static async Task<Real221Manifest> ProduceAsync(
        IReceiptBus bus,
        string jobId,
        string seedHashBlake2b,
        BigInteger d, BigInteger eExp, BigInteger n,
        CancellationToken ct = default)
    {
        if (bus is null) throw new ArgumentNullException(nameof(bus));
        if (string.IsNullOrWhiteSpace(jobId)) throw new ArgumentException($"{Ns}:job-id-empty", nameof(jobId));
        if (string.IsNullOrWhiteSpace(seedHashBlake2b)) throw new ArgumentException($"{Ns}:seed-hash-empty", nameof(seedHashBlake2b));

        var published = new List<(int BeatIndex, string BundleHash, string EnvelopeContentHash)>(CharterReceiptCount);

        for (int i = 0; i < CharterReceiptCount; i++)
        {
            ct.ThrowIfCancellationRequested();

            var bundle = DeterministicErseProposer.BuildAndSign(
                jobId: jobId,
                beatIndex: i,
                seedHashBlake2b: seedHashBlake2b,
                d: d, eExp: eExp, n: n);

            if (!ErseProposalBundleSigner.Verify(bundle, eExp, n))
                throw new InvalidOperationException($"{Ns}|bundle-verify-failed|beat={i}");
            foreach (var p in bundle.Proposals)
            {
                if (!ErseProposalSigner.Verify(p, eExp, n))
                    throw new InvalidOperationException($"{Ns}|proposal-verify-failed|beat={i}|axis={p.Axis}");
            }

            byte[] canonical = CanonicalCamelCase(bundle);
            // Envelope content hash = Blake2b-256 of the SignedEnvelopeContent
            // (schema|jobId|hash|signature|signedAtUtcIso|canonicalJson).
            // Stable + deterministic — independent of the underlying file format.
            string envelopeContentHash = ComputeEnvelopeContentHash(
                schema: ErseProposalBundle.SchemaTag,
                jobId: jobId,
                hash: bundle.BundleHashBlake2b,
                signatureHex: bundle.SignatureHex,
                signedAtUtcIso: FixedUtcIso,
                canonicalJson: canonical);

            var envelope = new ReceiptEnvelope(
                Schema: ErseProposalBundle.SchemaTag,
                JobId: jobId,
                Hash: bundle.BundleHashBlake2b,
                SignatureHex: bundle.SignatureHex,
                SignedAtUtcIso: FixedUtcIso,
                CanonicalJson: Encoding.UTF8.GetString(canonical));
            await bus.PublishAsync(envelope, ct).ConfigureAwait(false);

            published.Add((i, bundle.BundleHashBlake2b, envelopeContentHash));
        }

        // Round-trip through the bus to prove persistence is real.
        var roundTripped = await bus.ListAsync(jobId, ct).ConfigureAwait(false);
        if (roundTripped.Length != CharterReceiptCount)
            throw new InvalidOperationException($"{Ns}|round-trip-count-mismatch|got={roundTripped.Length}");

        // Map back: for each envelope on the bus, recompute the content hash and
        // demand byte-equality with the value we recorded at publish time.
        var byHash = new Dictionary<string, ReceiptEnvelope>(StringComparer.OrdinalIgnoreCase);
        foreach (var env in roundTripped)
        {
            if (!string.Equals(env.Schema, ErseProposalBundle.SchemaTag, StringComparison.Ordinal))
                throw new InvalidOperationException($"{Ns}|alien-schema|{env.Schema}");
            byHash[env.Hash] = env;
        }

        var receiptHashesBuilder = ImmutableArray.CreateBuilder<string>(CharterReceiptCount);
        var envelopeHashesBuilder = ImmutableArray.CreateBuilder<string>(CharterReceiptCount);
        foreach (var p in published)
        {
            if (!byHash.TryGetValue(p.BundleHash, out var env))
                throw new InvalidOperationException($"{Ns}|missing-envelope-on-bus|beat={p.BeatIndex}|hash={p.BundleHash}");
            string recomputed = ComputeEnvelopeContentHash(
                env.Schema, env.JobId, env.Hash, env.SignatureHex,
                env.SignedAtUtcIso, Encoding.UTF8.GetBytes(env.CanonicalJson));
            if (!string.Equals(recomputed, p.EnvelopeContentHash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"{Ns}|envelope-hash-mismatch|beat={p.BeatIndex}");
            receiptHashesBuilder.Add(p.BundleHash);
            envelopeHashesBuilder.Add(p.EnvelopeContentHash);
        }

        var receiptHashes = receiptHashesBuilder.MoveToImmutable();
        var envelopeHashes = envelopeHashesBuilder.MoveToImmutable();

        // Manifest-level Merkle over the receipt content hashes.
        var sb = new StringBuilder();
        sb.Append($"{Ns}.merkle:").Append(CharterReceiptCount);
        foreach (var h in receiptHashes) sb.Append('|').Append(h);
        var merkle = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);

        return new Real221Manifest(
            JobId: jobId,
            SeedHashBlake2b: seedHashBlake2b,
            TotalReceipts: CharterReceiptCount,
            ReceiptHashesBlake2b: receiptHashes,
            EnvelopeContentHashesBlake2b: envelopeHashes,
            ReceiptsMerkleHashBlake2b: Convert.ToHexString(merkle.Digest),
            ProducedAtUtcIso: FixedUtcIso);
    }

    /// <summary>
    /// Stable envelope-content hash. Mirrors the canonical bytes the
    /// FileReceiptBus stores on disk, minus the storage layout — so it
    /// is portable across bus implementations.
    /// </summary>
    public static string ComputeEnvelopeContentHash(
        string schema, string jobId, string hash, string signatureHex,
        string signedAtUtcIso, byte[] canonicalJson)
    {
        using var ms = new MemoryStream();
        WriteUtf8(ms, $"{Ns}.env:");
        WriteUtf8(ms, schema); ms.WriteByte((byte)'|');
        WriteUtf8(ms, jobId); ms.WriteByte((byte)'|');
        WriteUtf8(ms, hash); ms.WriteByte((byte)'|');
        WriteUtf8(ms, signatureHex); ms.WriteByte((byte)'|');
        WriteUtf8(ms, signedAtUtcIso); ms.WriteByte((byte)'|');
        ms.Write(canonicalJson, 0, canonicalJson.Length);
        var h = Blake2bHash.Hash(ms.ToArray(), 32);
        return Convert.ToHexString(h.Digest);
    }

    private static void WriteUtf8(MemoryStream ms, string s)
    {
        var b = Encoding.UTF8.GetBytes(s);
        ms.Write(b, 0, b.Length);
    }

    private static byte[] CanonicalCamelCase<T>(T value)
    {
        // Mirrors ErseController's envelope serialiser exactly.
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            JsonSerializer.Serialize(w, value, opts);
        }
        return ms.ToArray();
    }
}

public sealed record Real221Manifest(
    string JobId,
    string SeedHashBlake2b,
    int TotalReceipts,
    ImmutableArray<string> ReceiptHashesBlake2b,
    ImmutableArray<string> EnvelopeContentHashesBlake2b,
    string ReceiptsMerkleHashBlake2b,
    string ProducedAtUtcIso)
{
    public const string SchemaTag = "cinema.rcos.real221.manifest.v1";
}
