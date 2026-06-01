// Bharat Cinema OS · N4 sub-steps N4.3 + N4.5 · NativityBudgetLedgerSigner.
//
// NES pattern. Ns "cinema.nativity.budget.ledger". Charter triple
// D=2753, E=17, N=3233 for fixtures. Canonical JSON sorts the
// AcceptedSpendHashesBlake2b list ordinal so identical sets produce
// identical ledger hashes regardless of insertion order.
//
// N4.5: Append(license, ledger, spend, d, e, n) gates the spend via
// NativityBudgetGate.Authorize, then returns a new signed ledger
// with the spend hash inserted (sorted) and TotalSpentBp updated.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Nativity.V1.Budget;

public static class NativityBudgetLedgerSigner
{
    public const string Ns = "cinema.nativity.budget.ledger";

    /// <summary>
    /// Returns the empty signed ledger bound to <paramref name="license"/>:
    /// zero spends, zero total, same lane tag, license hash bound.
    /// Pre-condition: license must be signature-verified by caller
    /// (Authorize/Append will re-verify when used).
    /// </summary>
    public static NativityBudgetLedger Empty(CulturalFidelityLicense license, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(license);
        if (string.IsNullOrEmpty(license.LicenseHashBlake2b))
            throw new InvalidOperationException(Reason("license-unsigned"));
        if (!NativityLaneExtensions.TryParse(license.NativityLaneTag, out _))
            throw new InvalidOperationException(Reason("nativity-lane-unknown:" + license.NativityLaneTag));

        var unsigned = new NativityBudgetLedger(
            Schema:                     NativityBudgetLedger.SchemaTag,
            NativityLaneTag:            license.NativityLaneTag,
            LicenseHashBlake2b:         license.LicenseHashBlake2b,
            AcceptedSpendHashesBlake2b: Array.Empty<string>(),
            TotalSpentBp:               0,
            LedgerHashBlake2b:          "",
            SignatureHex:               "");
        return Sign(unsigned, d, eExp, n);
    }

    /// <summary>
    /// Authorize <paramref name="spend"/> against
    /// <paramref name="license"/>+<paramref name="ledger"/> via
    /// <see cref="NativityBudgetGate"/>, then return a new signed
    /// ledger with the spend hash appended (sorted) and total
    /// incremented. Re-applying the same signed spend is refused
    /// inside the gate (single-credit accounting).
    /// </summary>
    public static NativityBudgetLedger Append(
        CulturalFidelityLicense license,
        NativityBudgetLedger    ledger,
        NativityBudgetSpend     spend,
        BigInteger              d,
        BigInteger              eExp,
        BigInteger              n)
    {
        NativityBudgetGate.Authorize(license, ledger, spend, eExp, n);

        var next = new List<string>(ledger.AcceptedSpendHashesBlake2b)
        {
            spend.SpendHashBlake2b,
        };
        next.Sort(StringComparer.Ordinal);

        var unsigned = new NativityBudgetLedger(
            Schema:                     NativityBudgetLedger.SchemaTag,
            NativityLaneTag:            ledger.NativityLaneTag,
            LicenseHashBlake2b:         ledger.LicenseHashBlake2b,
            AcceptedSpendHashesBlake2b: next,
            TotalSpentBp:               ledger.TotalSpentBp + spend.FidelitySpentBp,
            LedgerHashBlake2b:          "",
            SignatureHex:               "");
        return Sign(unsigned, d, eExp, n);
    }

    private static byte[] CanonicalJson(NativityBudgetLedger r)
    {
        // Canonicalise list order (ordinal) so identical sets hash identically.
        var sorted = r.AcceptedSpendHashesBlake2b
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();
        var stripped = r with
        {
            AcceptedSpendHashesBlake2b = sorted,
            LedgerHashBlake2b          = "",
            SignatureHex               = "",
        };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static NativityBudgetLedger Sign(NativityBudgetLedger r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            LedgerHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(NativityBudgetLedger r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.LedgerHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))      return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.LedgerHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
