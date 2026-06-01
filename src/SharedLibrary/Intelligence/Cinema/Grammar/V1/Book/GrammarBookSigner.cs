// Bharat Cinema OS · E18.G3 — Grammar book signer.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Rule;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.Grammar.V1.Book;

public static class GrammarBookSigner
{
    public const string Ns = "cinema.cinema.grammar.book";

    public static GrammarBook Assemble(ImmutableArray<GrammarRule> rules, BigInteger eExp, BigInteger n)
    {
        if (rules.IsDefault) throw new InvalidOperationException(Reason("rules-default"));
        if (rules.Length == 0) throw new InvalidOperationException(Reason("rules-empty"));
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var r in rules)
        {
            if (!GrammarRuleSigner.Verify(r, eExp, n))
                throw new InvalidOperationException(Reason("rule-unsigned"));
            if (!ids.Add(r.RuleId))
                throw new InvalidOperationException(Reason("rule-id-duplicate"));
        }
        return new GrammarBook(
            Schema: GrammarBook.SchemaTag,
            Rules: rules,
            BookHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(GrammarBook b)
    {
        ArgumentNullException.ThrowIfNull(b);
        var stripped = b with { BookHashBlake2b = "", SignatureHex = "" };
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

    public static GrammarBook Sign(GrammarBook b, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(b);
        var bytes = CanonicalJson(b);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return b with
        {
            BookHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(GrammarBook b, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(b);
        if (string.IsNullOrEmpty(b.BookHashBlake2b)) return false;
        if (string.IsNullOrEmpty(b.SignatureHex)) return false;
        if (b.Rules.IsDefault) return false;
        var bytes = CanonicalJson(b);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), b.BookHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + b.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
