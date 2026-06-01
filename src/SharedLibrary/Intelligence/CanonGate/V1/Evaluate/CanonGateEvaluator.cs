// Bharat Cinema OS · E20.G4 — Canon gate aggregate evaluation.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.CanonGate.V1.License;
using SharedLibrary.Intelligence.CanonGate.V1.Rule;
using SharedLibrary.Intelligence.CanonGate.V1.Watermark;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.CanonGate.V1.Evaluate;

public static class CanonGateEvaluator
{
    public const string Ns = "cinema.gate.canon.evaluate";

    public static CanonGateReceipt Evaluate(
        ImmutableArray<CanonRule> rules,
        ImmutableArray<CanonFact> facts,
        ImmutableArray<LicenseChain> chains,
        byte[] outputBytes,
        string jobId,
        long seed,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        if (rules.IsDefault) throw new InvalidOperationException(Reason("rules-default"));
        if (facts.IsDefault) throw new InvalidOperationException(Reason("facts-default"));
        if (chains.IsDefault) throw new InvalidOperationException(Reason("chains-default"));
        foreach (var r in rules)
        {
            if (!CanonRuleSigner.Verify(r, eExp, n))
                throw new InvalidOperationException(Reason("rule-unsigned"));
        }
        foreach (var c in chains)
        {
            if (!LicenseChainSigner.Verify(c, eExp, n))
                throw new InvalidOperationException(Reason("chain-unsigned"));
        }

        var rulesConcat = string.Join("|", rules.Select(r => r.RuleHashBlake2b));
        var rulesHash = Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(rulesConcat), 32).Digest);

        var chainsConcat = string.Join("|", chains.Select(c => c.ChainHashBlake2b));
        var assetsHash = Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(chainsConcat), 32).Digest);

        var watermark = Convert.ToHexString(CanonWatermarkSigner.Compute(outputBytes, jobId, seed));

        var hardViolations = 0;
        var allViolations = new List<string>();
        foreach (var r in rules.OrderBy(r => r.RuleId, StringComparer.Ordinal))
        {
            var present = facts.Any(f =>
                string.Equals(f.Subject, r.Subject, StringComparison.Ordinal) &&
                string.Equals(f.Object, r.Object, StringComparison.Ordinal));
            var violated = (r.Predicate == CanonRule.PredicateMustBe && !present)
                        || (r.Predicate == CanonRule.PredicateMustNotBe && present);
            if (violated)
            {
                allViolations.Add(r.RuleId);
                if (r.Severity == CanonRule.SeverityHard) hardViolations++;
            }
        }
        var passed = hardViolations == 0;
        var violationsCat = string.Join("|", allViolations);

        var receipt = new CanonGateReceipt(
            Schema: CanonGateReceipt.SchemaTag,
            RulesHashBlake2b: rulesHash,
            AssetsHashBlake2b: assetsHash,
            WatermarkHashBlake2b: watermark,
            Passed: passed,
            ViolationsConcatenated: violationsCat,
            ReceiptHashBlake2b: "",
            SignatureHex: "");

        return Sign(receipt, d, eExp, n);
    }

    public static byte[] CanonicalJson(CanonGateReceipt r)
    {
        ArgumentNullException.ThrowIfNull(r);
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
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

    public static CanonGateReceipt Sign(CanonGateReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CanonGateReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
