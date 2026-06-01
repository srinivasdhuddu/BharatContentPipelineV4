// Bharat Cinema OS · N4 sub-step N4.2 · NativityBudgetSpendSigner.
//
// NES pattern. Ns "cinema.nativity.budget.spend". Charter triple
// D=2753, E=17, N=3233 for fixtures.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Nativity.V1.Budget;

public static class NativityBudgetSpendSigner
{
    public const string Ns = "cinema.nativity.budget.spend";

    public const int MinFidelitySpentBp = 1;
    public const int MaxFidelitySpentBp = 10000;

    public static NativityBudgetSpend Assemble(
        string nativityLaneTag,
        string planHashBlake2b,
        int    fidelitySpentBp,
        string rationale)
    {
        if (string.IsNullOrWhiteSpace(nativityLaneTag))
            throw new InvalidOperationException(Reason("nativity-lane-empty"));
        if (!NativityLaneExtensions.TryParse(nativityLaneTag, out _))
            throw new InvalidOperationException(Reason("nativity-lane-unknown:" + nativityLaneTag));
        if (string.IsNullOrEmpty(planHashBlake2b))
            throw new InvalidOperationException(Reason("plan-hash-empty"));
        if (fidelitySpentBp < MinFidelitySpentBp || fidelitySpentBp > MaxFidelitySpentBp)
            throw new InvalidOperationException(Reason("fidelity-spent-out-of-range"));
        if (string.IsNullOrWhiteSpace(rationale))
            throw new InvalidOperationException(Reason("rationale-empty"));

        return new NativityBudgetSpend(
            Schema:           NativityBudgetSpend.SchemaTag,
            NativityLaneTag:  nativityLaneTag,
            PlanHashBlake2b:  planHashBlake2b,
            FidelitySpentBp:  fidelitySpentBp,
            Rationale:        rationale,
            SpendHashBlake2b: "",
            SignatureHex:     "");
    }

    private static byte[] CanonicalJson(NativityBudgetSpend r)
    {
        var stripped = r with { SpendHashBlake2b = "", SignatureHex = "" };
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

    public static NativityBudgetSpend Sign(NativityBudgetSpend r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            SpendHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(NativityBudgetSpend r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.SpendHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))     return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.SpendHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
