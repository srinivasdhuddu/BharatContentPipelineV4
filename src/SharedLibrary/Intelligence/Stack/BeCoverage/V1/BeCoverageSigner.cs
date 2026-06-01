// Bharat Cinema OS · BE-1..BE-22 coverage signer.
//
// Mints + verifies signed BeRowBinding entries and bundles them into a
// signed BeCoverageManifest. Mirrors AimClaimEvidenceBindingSigner /
// AimLedgerSigner shape verbatim: canonical JSON -> Blake2b-256 ->
// textbook RSA modular sign.
//
// Reason-trace Ns family:
//   "rcos.stack.be-coverage.row"      (per-row mint/verify)
//   "rcos.stack.be-coverage.manifest" (manifest mint/verify)

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Stack.BeCoverage.V1;

public static class BeCoverageSigner
{
    public const string NsRow      = "rcos.stack.be-coverage.row";
    public const string NsManifest = "rcos.stack.be-coverage.manifest";

    private static readonly string[] AllowedStatuses =
    {
        BeRowBinding.StatusShipped,
        BeRowBinding.StatusPartiallyShipped,
        BeRowBinding.StatusLocked,
        BeRowBinding.StatusNotStarted,
        BeRowBinding.StatusHeld,
    };

    // ─── row mint / verify ──────────────────────────────────────────

    public static BeRowBinding MintRow(
        int    beId,
        string name,
        string layer,
        string owningTaskRelativePath,
        string shipStatus,
        string primaryTool,
        string ownerService,
        string honestGap,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        if (beId < 1 || beId > 22)
            throw new InvalidOperationException(ReasonRow($"be-id-out-of-range:{beId}"));
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException(ReasonRow("name-empty"));
        if (string.IsNullOrWhiteSpace(layer))
            throw new InvalidOperationException(ReasonRow("layer-empty"));
        if (string.IsNullOrWhiteSpace(primaryTool))
            throw new InvalidOperationException(ReasonRow("primary-tool-empty"));
        if (string.IsNullOrWhiteSpace(ownerService))
            throw new InvalidOperationException(ReasonRow("owner-service-empty"));
        if (!AllowedStatuses.Contains(shipStatus, StringComparer.Ordinal))
            throw new InvalidOperationException(ReasonRow($"status-invalid:{shipStatus}"));

        // Status semantics:
        //   shipped          -> path required, honestGap MUST be empty.
        //   partially-shipped/locked/not-started -> path required, honestGap required.
        //   held             -> path MUST be empty, honestGap required.
        if (shipStatus == BeRowBinding.StatusHeld)
        {
            if (!string.IsNullOrEmpty(owningTaskRelativePath))
                throw new InvalidOperationException(ReasonRow("held-must-have-no-task-path"));
            if (string.IsNullOrWhiteSpace(honestGap))
                throw new InvalidOperationException(ReasonRow("held-missing-honest-gap"));
        }
        else
        {
            if (string.IsNullOrWhiteSpace(owningTaskRelativePath))
                throw new InvalidOperationException(ReasonRow($"{shipStatus}-missing-task-path"));
            if (shipStatus == BeRowBinding.StatusShipped)
            {
                if (!string.IsNullOrEmpty(honestGap))
                    throw new InvalidOperationException(ReasonRow("shipped-must-have-no-honest-gap"));
            }
            else
            {
                if (string.IsNullOrWhiteSpace(honestGap))
                    throw new InvalidOperationException(ReasonRow($"{shipStatus}-missing-honest-gap"));
            }
        }

        var unsigned = new BeRowBinding(
            Schema: BeRowBinding.SchemaTag,
            BeId: beId,
            Name: name,
            Layer: layer,
            OwningTaskRelativePath: owningTaskRelativePath ?? "",
            ShipStatus: shipStatus,
            PrimaryTool: primaryTool,
            OwnerService: ownerService,
            HonestGap: honestGap ?? "",
            RowHashBlake2b: "",
            SignatureHex: "");

        return SignRow(unsigned, d, eExp, n);
    }

    public static bool VerifyRow(BeRowBinding row, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (string.IsNullOrEmpty(row.RowHashBlake2b)) return false;
        if (string.IsNullOrEmpty(row.SignatureHex))   return false;
        if (!string.Equals(row.Schema, BeRowBinding.SchemaTag, StringComparison.Ordinal))
            return false;

        var bytes = RowCanonicalJson(row);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), row.RowHashBlake2b,
                           StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + row.SignatureHex,
                                 NumberStyles.HexNumber,
                                 CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    // ─── manifest mint / verify ────────────────────────────────────

    public static BeCoverageManifest MintManifest(
        IReadOnlyList<BeRowBinding> rows,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count != BeCoverageManifest.ExpectedRowCount)
            throw new InvalidOperationException(ReasonManifest($"row-count-must-be-22:{rows.Count}"));

        // Order pin: BeId 1..22 strict ascending, no gaps/dupes.
        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            if (r is null)
                throw new InvalidOperationException(ReasonManifest($"row-{i + 1}-null"));
            if (r.BeId != i + 1)
                throw new InvalidOperationException(
                    ReasonManifest($"row-order-violation:slot={i + 1}:got={r.BeId}"));
            if (!VerifyRow(r, eExp, n))
                throw new InvalidOperationException(
                    ReasonManifest($"row-{r.BeId}-verify-failed"));
        }

        var shipped   = rows.Count(r => r.ShipStatus == BeRowBinding.StatusShipped);
        var partial   = rows.Count(r => r.ShipStatus == BeRowBinding.StatusPartiallyShipped);
        var locked    = rows.Count(r => r.ShipStatus == BeRowBinding.StatusLocked);
        var notStart  = rows.Count(r => r.ShipStatus == BeRowBinding.StatusNotStarted);
        var held      = rows.Count(r => r.ShipStatus == BeRowBinding.StatusHeld);

        var unsigned = new BeCoverageManifest(
            Schema: BeCoverageManifest.SchemaTag,
            Rows: rows.ToArray(),
            ShippedCount: shipped,
            PartiallyShippedCount: partial,
            LockedCount: locked,
            NotStartedCount: notStart,
            HeldCount: held,
            ManifestHashBlake2b: "",
            SignatureHex: "");

        return SignManifest(unsigned, d, eExp, n);
    }

    public static bool VerifyManifest(BeCoverageManifest manifest, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (string.IsNullOrEmpty(manifest.ManifestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(manifest.SignatureHex))        return false;
        if (!string.Equals(manifest.Schema, BeCoverageManifest.SchemaTag, StringComparison.Ordinal))
            return false;
        if (manifest.Rows is null) return false;
        if (manifest.Rows.Count != BeCoverageManifest.ExpectedRowCount) return false;

        for (var i = 0; i < manifest.Rows.Count; i++)
        {
            var r = manifest.Rows[i];
            if (r is null) return false;
            if (r.BeId != i + 1) return false;
            if (!VerifyRow(r, eExp, n)) return false;
        }

        if (manifest.ShippedCount          != manifest.Rows.Count(r => r.ShipStatus == BeRowBinding.StatusShipped))          return false;
        if (manifest.PartiallyShippedCount != manifest.Rows.Count(r => r.ShipStatus == BeRowBinding.StatusPartiallyShipped)) return false;
        if (manifest.LockedCount           != manifest.Rows.Count(r => r.ShipStatus == BeRowBinding.StatusLocked))           return false;
        if (manifest.NotStartedCount       != manifest.Rows.Count(r => r.ShipStatus == BeRowBinding.StatusNotStarted))       return false;
        if (manifest.HeldCount             != manifest.Rows.Count(r => r.ShipStatus == BeRowBinding.StatusHeld))             return false;

        var bytes = ManifestCanonicalJson(manifest);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), manifest.ManifestHashBlake2b,
                           StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + manifest.SignatureHex,
                                 NumberStyles.HexNumber,
                                 CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    // ─── canonical-JSON + sign helpers ─────────────────────────────

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented        = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy  = null,
        NumberHandling       = JsonNumberHandling.Strict,
    };

    private static byte[] RowCanonicalJson(BeRowBinding r)
    {
        var stripped = r with { RowHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        JsonSerializer.Serialize(ms, stripped, JsonOpts);
        return ms.ToArray();
    }

    private static byte[] ManifestCanonicalJson(BeCoverageManifest m)
    {
        var stripped = m with { ManifestHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        JsonSerializer.Serialize(ms, stripped, JsonOpts);
        return ms.ToArray();
    }

    private static BeRowBinding SignRow(
        BeRowBinding unsigned, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = RowCanonicalJson(unsigned);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return unsigned with
        {
            RowHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex   = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static BeCoverageManifest SignManifest(
        BeCoverageManifest unsigned, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = ManifestCanonicalJson(unsigned);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return unsigned with
        {
            ManifestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static string ReasonRow(string detail)      => $"{NsRow}|{detail}";
    public static string ReasonManifest(string detail) => $"{NsManifest}|{detail}";
}
