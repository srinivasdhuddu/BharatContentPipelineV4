// Bharat Cinema OS · Tier 4.10 · PrivacyBudget signer + service.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.PrivacyBudget.V1;

public static class PrivacyBudgetSigner
{
    public const string Ns = "cinema.privacy.budget.record";

    public static PrivacyBudgetRecord Mint(
        string scopeId,
        IReadOnlyDictionary<PrivacyAxisId, double> epsilonByAxis,
        IReadOnlyDictionary<PrivacyAxisId, double> spentByAxis,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(scopeId))
            throw new InvalidOperationException(Reason("scope-blank"));
        ValidateAxisMap(epsilonByAxis, nameof(epsilonByAxis), allowZero: true);
        ValidateAxisMap(spentByAxis,   nameof(spentByAxis),   allowZero: true);
        if (epsilonByAxis.Count != PrivacyBudgetRecord.AxisCardinality)
            throw new InvalidOperationException(Reason($"epsilon-axis-count|{epsilonByAxis.Count}"));
        if (spentByAxis.Count   != PrivacyBudgetRecord.AxisCardinality)
            throw new InvalidOperationException(Reason($"spent-axis-count|{spentByAxis.Count}"));
        foreach (var axis in Enum.GetValues<PrivacyAxisId>())
        {
            if (!epsilonByAxis.ContainsKey(axis))
                throw new InvalidOperationException(Reason($"epsilon-missing-axis|{axis}"));
            if (!spentByAxis.ContainsKey(axis))
                throw new InvalidOperationException(Reason($"spent-missing-axis|{axis}"));
            if (spentByAxis[axis] > epsilonByAxis[axis])
                throw new InvalidOperationException(Reason($"spent-exceeds-epsilon|{axis}|{spentByAxis[axis]}|{epsilonByAxis[axis]}"));
        }

        var epsHash = ComputeAxisHash(epsilonByAxis);

        var draft = new PrivacyBudgetRecord(
            Schema:                PrivacyBudgetRecord.SchemaTag,
            ScopeId:               scopeId,
            EpsilonByAxis:         epsilonByAxis,
            SpentByAxis:           spentByAxis,
            EpsilonHashBlake2bHex: epsHash,
            BudgetHashBlake2bHex:  "",
            SignatureHex:          "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            BudgetHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PrivacyBudgetRecord r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != PrivacyBudgetRecord.SchemaTag) return false;
        try { ValidateAxisMap(r.EpsilonByAxis, "eps", true); ValidateAxisMap(r.SpentByAxis, "spent", true); }
        catch { return false; }
        if (r.EpsilonByAxis.Count != PrivacyBudgetRecord.AxisCardinality) return false;
        if (r.SpentByAxis.Count   != PrivacyBudgetRecord.AxisCardinality) return false;
        foreach (var axis in Enum.GetValues<PrivacyAxisId>())
        {
            if (!r.EpsilonByAxis.ContainsKey(axis)) return false;
            if (!r.SpentByAxis.ContainsKey(axis)) return false;
            if (r.SpentByAxis[axis] > r.EpsilonByAxis[axis]) return false;
        }
        var expectedEps = ComputeAxisHash(r.EpsilonByAxis);
        if (!string.Equals(expectedEps, r.EpsilonHashBlake2bHex, StringComparison.Ordinal)) return false;

        var draft = r with { BudgetHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.BudgetHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static void ValidateAxisMap(IReadOnlyDictionary<PrivacyAxisId, double> map, string name, bool allowZero)
    {
        if (map is null) throw new InvalidOperationException(Reason($"{name}-null"));
        foreach (var (axis, v) in map)
        {
            if (!Enum.IsDefined(typeof(PrivacyAxisId), axis))
                throw new InvalidOperationException(Reason($"{name}-axis-undef|{axis}"));
            if (double.IsNaN(v) || double.IsInfinity(v))
                throw new InvalidOperationException(Reason($"{name}-not-finite|{axis}"));
            if (v < PrivacyBudgetRecord.EpsilonMin || v > PrivacyBudgetRecord.EpsilonMax)
                throw new InvalidOperationException(Reason($"{name}-oor|{axis}|{v}"));
            if (!allowZero && v == 0.0)
                throw new InvalidOperationException(Reason($"{name}-zero|{axis}"));
        }
    }

    private static string ComputeAxisHash(IReadOnlyDictionary<PrivacyAxisId, double> map)
    {
        var sb = new StringBuilder();
        foreach (var axis in map.Keys.OrderBy(a => (int)a))
            sb.Append((int)axis).Append(':').Append(map[axis].ToString("R", CultureInfo.InvariantCulture)).Append(';');
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }

    private static byte[] CanonicalJson(PrivacyBudgetRecord r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",   r.Schema);
            w.WriteString("scope",    r.ScopeId);
            w.WriteString("eps_hash", r.EpsilonHashBlake2bHex);
            w.WriteStartArray("eps");
            foreach (var k in r.EpsilonByAxis.Keys.OrderBy(a => (int)a))
            {
                w.WriteStartObject(); w.WriteNumber("a", (int)k); w.WriteNumber("v", r.EpsilonByAxis[k]); w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("spent");
            foreach (var k in r.SpentByAxis.Keys.OrderBy(a => (int)a))
            {
                w.WriteStartObject(); w.WriteNumber("a", (int)k); w.WriteNumber("v", r.SpentByAxis[k]); w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class PrivacyBudgetService
{
    public const string Ns = "cinema.privacy.budget.service";

    /// <summary>True if remaining budget on axis is ≤ 0.</summary>
    public static bool IsFrozen(PrivacyBudgetRecord r, PrivacyAxisId axis)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (!Enum.IsDefined(typeof(PrivacyAxisId), axis))
            throw new InvalidOperationException(Reason($"axis-undef|{axis}"));
        return r.EpsilonByAxis[axis] - r.SpentByAxis[axis] <= 0.0;
    }

    /// <summary>
    /// Pure-functional debit. Returns a new (re-signed) record with the
    /// charge applied. Throws if delta &lt; 0 or would exceed epsilon.
    /// </summary>
    public static PrivacyBudgetRecord Charge(
        PrivacyBudgetRecord r, PrivacyAxisId axis, double delta,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (!Enum.IsDefined(typeof(PrivacyAxisId), axis))
            throw new InvalidOperationException(Reason($"axis-undef|{axis}"));
        if (double.IsNaN(delta) || double.IsInfinity(delta) || delta < 0.0)
            throw new InvalidOperationException(Reason($"delta-not-finite-or-negative|{delta}"));
        if (IsFrozen(r, axis))
            throw new InvalidOperationException(Reason($"axis-frozen|{axis}"));

        var newSpent = new Dictionary<PrivacyAxisId, double>();
        foreach (var (a, v) in r.SpentByAxis) newSpent[a] = v;
        var proposed = newSpent[axis] + delta;
        if (proposed > r.EpsilonByAxis[axis])
            throw new InvalidOperationException(Reason($"charge-exceeds-epsilon|{axis}|{proposed}|{r.EpsilonByAxis[axis]}"));
        newSpent[axis] = proposed;

        return PrivacyBudgetSigner.Mint(r.ScopeId, r.EpsilonByAxis, newSpent, d, eExp, n);
    }

    /// <summary>
    /// Deterministic 64-hex extension downstream caches MUST append to
    /// their replayable-cache key so a Frozen scope cannot collide with
    /// the same input that was cached before exhaustion.
    /// </summary>
    public static string ComposeCacheKeyExtension(
        PrivacyBudgetRecord r,
        long seed,
        string weightsHashHex,
        string inputHashHex)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(weightsHashHex)) throw new InvalidOperationException(Reason("weights-hex-blank"));
        if (string.IsNullOrEmpty(inputHashHex))   throw new InvalidOperationException(Reason("input-hex-blank"));

        var sb = new StringBuilder();
        sb.Append(r.BudgetHashBlake2bHex).Append('|')
          .Append(seed).Append('|')
          .Append(weightsHashHex).Append('|')
          .Append(inputHashHex).Append('|');
        // Frozen-axis bitmap → forces different key once any axis is frozen.
        foreach (var axis in Enum.GetValues<PrivacyAxisId>().OrderBy(a => (int)a))
            sb.Append((int)axis).Append(IsFrozen(r, axis) ? 'F' : '_');
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
