// Bharat Cinema OS · E25 — Story DSL parser & signer.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.StoryDsl.V1;

public static class StoryDslParser
{
    public const string Ns = "cinema.dsl.plan";

    private static readonly HashSet<string> Moods = new(StringComparer.Ordinal)
    { "reflective", "intense", "joyful", "somber", "heroic" };
    // P-CLEAN S9: pilot character whitelist removed. Replacement is the
    // N18 Phase U `CharacterRegistry` accessed via `ICharacterRoster`.
    // Until that registry lands, this parser accepts ANY non-empty token
    // as a character name; downstream signers carry the binding contract.
    private static readonly HashSet<string> Characters = new(StringComparer.Ordinal);
    private static readonly HashSet<string> Virtues = new(StringComparer.Ordinal)
    { "loyalty", "courage", "devotion", "wisdom", "sacrifice" };
    private static readonly HashSet<string> Languages = new(StringComparer.Ordinal)
    { "tamil", "hindi", "sanskrit", "english", "telugu" };

    public static StoryDslPlanIntent Parse(string source)
    {
        if (string.IsNullOrWhiteSpace(source))
            throw new InvalidOperationException(Reason("source-text-empty"));

        var normalized = source.Trim().ToLowerInvariant();
        var tokens = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length != 5)
            throw new InvalidOperationException(Reason("token-count-mismatch"));

        var durTok = tokens[0];
        if (durTok.Length < 2 || durTok[^1] != 's')
            throw new InvalidOperationException(Reason("duration-malformed"));
        if (!int.TryParse(durTok[..^1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var dur))
            throw new InvalidOperationException(Reason("duration-malformed"));
        if (dur <= 0)
            throw new InvalidOperationException(Reason("duration-non-positive"));

        var mood = tokens[1]; if (!Moods.Contains(mood)) throw new InvalidOperationException(Reason("mood-unknown"));
        var character = tokens[2];
        if (string.IsNullOrWhiteSpace(character))
            throw new InvalidOperationException(Reason("character-empty"));
        // P-CLEAN S9: literal whitelist removed; N18 Phase U registry will
        // re-introduce the validation as a data-driven signed lookup.
        if (Characters.Count > 0 && !Characters.Contains(character))
            throw new InvalidOperationException(Reason("character-unknown"));
        var virtue = tokens[3]; if (!Virtues.Contains(virtue)) throw new InvalidOperationException(Reason("virtue-unknown"));
        var language = tokens[4]; if (!Languages.Contains(language)) throw new InvalidOperationException(Reason("language-unknown"));

        var canonicalSource = $"{dur}s {mood} {character} {virtue} {language}";
        var srcHash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(canonicalSource), 32);

        return new StoryDslPlanIntent(
            StoryDslPlanIntent.SchemaTag,
            canonicalSource,
            dur, mood, character, virtue, language,
            Convert.ToHexString(srcHash.Digest),
            "",
            "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(StoryDslPlanIntent r)
    {
        var stripped = r with { PlanHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static StoryDslPlanIntent Sign(StoryDslPlanIntent r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            PlanHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(StoryDslPlanIntent r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.PlanHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.PlanHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
