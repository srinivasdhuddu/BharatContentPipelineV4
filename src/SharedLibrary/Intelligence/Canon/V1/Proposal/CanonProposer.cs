// Bharat Cinema OS · E17.C5 — Canon proposer.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Canon.V1.Corpus;
using SharedLibrary.Intelligence.Canon.V1.Lookup;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Canon.V1.Proposal;

public static class CanonProposer
{
    public const string Ns = "cinema.canon.proposal";

    public static ImmutableArray<CanonProposal> Propose(
        CanonCorpus corpus,
        string archetypeTag,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(corpus);
        var matches = CanonLookup.MatchByArchetype(corpus, archetypeTag, eExp, n);
        if (matches.Length == 0) return ImmutableArray<CanonProposal>.Empty;

        // Affinity per entry id = sum of incoming-link AffinityMicro.
        var affinityByEntry = corpus.Links
            .GroupBy(l => l.ToEntryId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Sum(l => l.AffinityMicro), StringComparer.Ordinal);

        // Compute (entry, affinity) ordered by affinity desc then entry-id ordinal.
        var ranked = matches
            .Select(e => (Entry: e, Affinity: affinityByEntry.TryGetValue(e.EntryId, out var a) ? a : 0L))
            .OrderByDescending(t => t.Affinity)
            .ThenBy(t => t.Entry.EntryId, StringComparer.Ordinal)
            .ToImmutableArray();

        var builder = ImmutableArray.CreateBuilder<CanonProposal>(ranked.Length);
        for (int i = 0; i < ranked.Length; i++)
        {
            long? altScore = null;
            if (ranked.Length > 1)
                altScore = i == 0 ? ranked[1].Affinity : ranked[0].Affinity;
            var altText = altScore.HasValue ? altScore.Value.ToString(CultureInfo.InvariantCulture) : "none";
            var counterfactual = $"{Ns}|entry:{ranked[i].Entry.EntryId}|affinity:{ranked[i].Affinity.ToString(CultureInfo.InvariantCulture)}|alt:{altText}";
            var p = new CanonProposal(
                Schema: CanonProposal.SchemaTag,
                CorpusHashBlake2b: corpus.CorpusHashBlake2b,
                EntryId: ranked[i].Entry.EntryId,
                AffinityMicro: ranked[i].Affinity,
                CounterfactualReason: counterfactual,
                NeverGatesDeterminism: true,
                ProposalHashBlake2b: "",
                SignatureHex: "");
            builder.Add(Sign(p, d, eExp, n));
        }
        return builder.ToImmutable();
    }

    public static byte[] CanonicalJson(CanonProposal p)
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

    public static CanonProposal Sign(CanonProposal p, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(p);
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

    public static bool Verify(CanonProposal p, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(p);
        if (string.IsNullOrEmpty(p.ProposalHashBlake2b)) return false;
        if (string.IsNullOrEmpty(p.SignatureHex)) return false;
        if (!p.NeverGatesDeterminism) return false;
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
