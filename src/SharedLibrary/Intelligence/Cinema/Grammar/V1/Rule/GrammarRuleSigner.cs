// Bharat Cinema OS · E18.G2 — Grammar rule signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.Grammar.V1.Rule;

public static class GrammarRuleSigner
{
    public const string Ns = "cinema.cinema.grammar.rule";

    public static GrammarRule Assemble(string ruleId, string beatTag, string framingTag, string movementTag, long weightMicro)
    {
        if (string.IsNullOrWhiteSpace(ruleId)) throw new InvalidOperationException(Reason("rule-id-empty"));
        if (string.IsNullOrWhiteSpace(beatTag)) throw new InvalidOperationException(Reason("beat-tag-empty"));
        if (string.IsNullOrWhiteSpace(framingTag)) throw new InvalidOperationException(Reason("framing-tag-empty"));
        if (string.IsNullOrWhiteSpace(movementTag)) throw new InvalidOperationException(Reason("movement-tag-empty"));
        if (weightMicro < 0) throw new InvalidOperationException(Reason("weight-negative"));
        return new GrammarRule(
            Schema: GrammarRule.SchemaTag,
            RuleId: ruleId,
            BeatTag: beatTag,
            RecommendedFramingTag: framingTag,
            RecommendedMovementTag: movementTag,
            WeightMicro: weightMicro,
            RuleHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(GrammarRule r)
    {
        ArgumentNullException.ThrowIfNull(r);
        var stripped = r with { RuleHashBlake2b = "", SignatureHex = "" };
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

    public static GrammarRule Sign(GrammarRule r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            RuleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(GrammarRule r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.RuleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.RuleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
