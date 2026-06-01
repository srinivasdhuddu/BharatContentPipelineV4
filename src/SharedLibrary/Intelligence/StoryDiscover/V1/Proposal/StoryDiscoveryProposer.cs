// Bharat Cinema OS · E16.D5 — Story proposal signer + proposer.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.StoryDiscover.V1.Graph;
using SharedLibrary.Intelligence.StoryDiscover.V1.Search;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.StoryDiscover.V1.Proposal;

public static class StoryDiscoveryProposer
{
    public const string Ns = "cinema.story.discover.proposal";

    public static ImmutableArray<StoryProposal> Propose(
        StoryGraph graph,
        string rootNodeId,
        int maxDepth,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var paths = StoryPathSearch.RankPaths(graph, rootNodeId, maxDepth, eExp, n);
        if (paths.Length == 0) return ImmutableArray<StoryProposal>.Empty;

        var builder = ImmutableArray.CreateBuilder<StoryProposal>(paths.Length);
        for (int i = 0; i < paths.Length; i++)
        {
            var pc = paths[i];
            long? altScore = null;
            if (paths.Length > 1)
            {
                // best-other: top path's score, unless we ARE the top — then the next-best.
                altScore = i == 0 ? paths[1].ScoreMicro : paths[0].ScoreMicro;
            }
            var altText = altScore.HasValue
                ? altScore.Value.ToString(CultureInfo.InvariantCulture)
                : "none";
            var pathJoin = string.Join('>', pc.PathNodeIds);
            var counterfactual = $"{Ns}|score:{pc.ScoreMicro.ToString(CultureInfo.InvariantCulture)}|path:{pathJoin}|alt:{altText}";
            var prop = new StoryProposal(
                Schema: StoryProposal.SchemaTag,
                GraphHashBlake2b: graph.GraphHashBlake2b,
                PathNodeIds: pc.PathNodeIds,
                ScoreMicro: pc.ScoreMicro,
                CounterfactualReason: counterfactual,
                NeverGatesDeterminism: true,
                ProposalHashBlake2b: "",
                SignatureHex: "");
            builder.Add(Sign(prop, d, eExp, n));
        }
        return builder.ToImmutable();
    }

    public static byte[] CanonicalJson(StoryProposal p)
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

    public static StoryProposal Sign(StoryProposal p, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(StoryProposal p, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(p);
        if (string.IsNullOrEmpty(p.ProposalHashBlake2b)) return false;
        if (string.IsNullOrEmpty(p.SignatureHex)) return false;
        if (!p.NeverGatesDeterminism) return false;
        if (p.PathNodeIds.IsDefault) return false;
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
