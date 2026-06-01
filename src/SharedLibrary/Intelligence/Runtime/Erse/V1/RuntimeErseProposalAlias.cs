// Bharat Cinema OS · Stream 12 — Runtime.Erse.V1 strict-Ns alias.
//
// Per TASK_STREAM_12_LONG_HORIZON.md acceptance criteria:
//   "Reason-trace `Ns = runtime.erse.v1`."
// Today ERSE is shipped under Ns `cinema.erse.proposal` / `cinema.erse.bundle`
// per the original E49 commit. To satisfy the runtime-strict naming
// rider without breaking pre-existing receipts, this file ships a
// signed alias-envelope that wraps a verified ErseProposalBundle
// under the strict runtime namespace.
//
// CIL constraint #2: replayable by (seed, modelVersion.weightsHash,
// inputCanonicalHashBlake2b). The alias carries InputCanonicalHash and
// the bundle's BeatIndex/JobId; the wrapped bundle is the deterministic
// output of DeterministicErseProposer for that input.
//
// Ns: runtime.erse.v1
// Pure-static, deterministic, RSA-signed. Fail-closed on unverified
// inner bundle.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Erse.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Erse.V1;

public sealed record RuntimeErseProposalAliasReceipt(
    string Schema,
    string JobId,
    int BeatIndex,
    int ProposalCount,
    string InnerBundleHashBlake2b,
    string InnerBundleSchema,
    string InputCanonicalHashBlake2b,
    string AliasHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "runtime.erse.v1.alias.v1";
}

public static class RuntimeErseProposalAlias
{
    public const string Ns = "runtime.erse.v1";

    public static RuntimeErseProposalAliasReceipt Wrap(
        ErseProposalBundle bundle,
        string inputCanonicalHashBlake2b,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        if (string.IsNullOrWhiteSpace(inputCanonicalHashBlake2b))
            throw new InvalidOperationException(Reason("input-canonical-hash-empty"));
        if (inputCanonicalHashBlake2b.Length != 64)
            throw new InvalidOperationException(Reason("input-canonical-hash-length"));
        if (!ErseProposalBundleSigner.Verify(bundle, eExp, n))
            throw new InvalidOperationException(Reason("bundle-unverified"));
        // Every proposal must already be verified + carry NeverGatesDeterminism.
        foreach (var p in bundle.Proposals)
        {
            if (!ErseProposalSigner.Verify(p, eExp, n))
                throw new InvalidOperationException(Reason("proposal-unverified"));
            if (!p.NeverGatesDeterminism)
                throw new InvalidOperationException(Reason("proposal-gates-determinism"));
        }

        var draft = new RuntimeErseProposalAliasReceipt(
            Schema: RuntimeErseProposalAliasReceipt.SchemaTag,
            JobId: bundle.JobId,
            BeatIndex: bundle.BeatIndex,
            ProposalCount: bundle.Proposals.Length,
            InnerBundleHashBlake2b: bundle.BundleHashBlake2b,
            InnerBundleSchema: bundle.Schema,
            InputCanonicalHashBlake2b: inputCanonicalHashBlake2b,
            AliasHashBlake2b: "",
            SignatureHex: "");
        return Sign(draft, d, n);
    }

    public static bool Verify(RuntimeErseProposalAliasReceipt a, BigInteger eExp, BigInteger n)
    {
        if (a is null) return false;
        if (a.Schema != RuntimeErseProposalAliasReceipt.SchemaTag) return false;
        if (string.IsNullOrEmpty(a.AliasHashBlake2b) || string.IsNullOrEmpty(a.SignatureHex)) return false;
        if (string.IsNullOrEmpty(a.InnerBundleHashBlake2b) || a.InnerBundleHashBlake2b.Length != 64) return false;
        if (string.IsNullOrEmpty(a.InputCanonicalHashBlake2b) || a.InputCanonicalHashBlake2b.Length != 64) return false;
        if (a.ProposalCount <= 0) return false;
        if (a.BeatIndex < 0) return false;
        if (a.InnerBundleSchema != ErseProposalBundle.SchemaTag) return false;

        var bytes = Canonical(a);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), a.AliasHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + a.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static RuntimeErseProposalAliasReceipt Sign(RuntimeErseProposalAliasReceipt a, BigInteger d, BigInteger n)
    {
        var bytes = Canonical(a);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return a with
        {
            AliasHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] Canonical(RuntimeErseProposalAliasReceipt a)
    {
        var stripped = a with { AliasHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteString("jobId", stripped.JobId);
            w.WriteNumber("beatIndex", stripped.BeatIndex);
            w.WriteNumber("proposalCount", stripped.ProposalCount);
            w.WriteString("innerBundleHash", stripped.InnerBundleHashBlake2b);
            w.WriteString("innerBundleSchema", stripped.InnerBundleSchema);
            w.WriteString("inputCanonicalHash", stripped.InputCanonicalHashBlake2b);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
