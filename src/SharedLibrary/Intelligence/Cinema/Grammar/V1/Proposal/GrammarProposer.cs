// Bharat Cinema OS · E18.G5 — Grammar proposer (proposal-only).
//
// CIL #1: behind determinism, proposal-only. CIL #3:
// counterfactual on every emission.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Book;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Lookup;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Rule;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.Grammar.V1.Proposal;

public static class GrammarProposer
{
    public const string Ns = "cinema.cinema.grammar.proposal";

    public static ImmutableArray<ShotProposal> Propose(
        GrammarBook book,
        string beatTag,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(book);
        ArgumentNullException.ThrowIfNull(beatTag);
        if (!GrammarBookSigner.Verify(book, eExp, n))
            throw new InvalidOperationException(Reason("book-unsigned"));
        if (string.IsNullOrWhiteSpace(beatTag))
            throw new InvalidOperationException(Reason("beat-tag-empty"));

        var matches = GrammarLookup.MatchByBeat(book, beatTag, eExp, n);
        if (matches.Length == 0) return ImmutableArray<ShotProposal>.Empty;

        // Best alternative per rule = highest-weight other match;
        // ties broken by ordinal RuleId.
        var byWeight = matches
            .OrderByDescending(r => r.WeightMicro)
            .ThenBy(r => r.RuleId, StringComparer.Ordinal)
            .ToImmutableArray();

        var builder = ImmutableArray.CreateBuilder<ShotProposal>(matches.Length);
        foreach (var r in matches)
        {
            string altId = "none";
            foreach (var cand in byWeight)
            {
                if (!string.Equals(cand.RuleId, r.RuleId, StringComparison.Ordinal))
                { altId = cand.RuleId; break; }
            }
            var counterfactual = string.Create(CultureInfo.InvariantCulture,
                $"{Ns}|rule:{r.RuleId}|weight:{r.WeightMicro}|alt:{altId}");

            var body = new ShotProposal(
                Schema: ShotProposal.SchemaTag,
                BookHashBlake2b: book.BookHashBlake2b,
                RuleId: r.RuleId,
                BeatTag: r.BeatTag,
                RecommendedFramingTag: r.RecommendedFramingTag,
                RecommendedMovementTag: r.RecommendedMovementTag,
                WeightMicro: r.WeightMicro,
                CounterfactualReason: counterfactual,
                NeverGatesDeterminism: true,
                ProposalHashBlake2b: "",
                SignatureHex: "");
            builder.Add(Sign(body, d, eExp, n));
        }
        return builder.MoveToImmutable();
    }

    public static byte[] CanonicalJson(ShotProposal p)
    {
        ArgumentNullException.ThrowIfNull(p);
        var stripped = p with { ProposalHashBlake2b = "", SignatureHex = "" };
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

    public static ShotProposal Sign(ShotProposal p, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return p with
        {
            ProposalHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ShotProposal p, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(p);
        if (string.IsNullOrEmpty(p.ProposalHashBlake2b)) return false;
        if (string.IsNullOrEmpty(p.SignatureHex)) return false;
        var bytes = CanonicalJson(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.ProposalHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
