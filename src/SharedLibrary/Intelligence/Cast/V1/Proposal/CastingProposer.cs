// Bharat Cinema OS · E19.K5 — Casting proposer (CIL #1+#3).

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cast.V1.Candidate;
using SharedLibrary.Intelligence.Cast.V1.Matcher;
using SharedLibrary.Intelligence.Cast.V1.Pool;
using SharedLibrary.Intelligence.Cast.V1.Query;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cast.V1.Proposal;

public static class CastingProposer
{
    public const string Ns = "cinema.cast.proposal";

    public static ImmutableArray<CastingProposal> Propose(
        CastingPool pool, CastingQuery query, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(query);
        if (!CastingPoolSigner.Verify(pool, eExp, n)) throw new InvalidOperationException(Reason("pool-unsigned"));
        if (!CastingQuerySigner.Verify(query, eExp, n)) throw new InvalidOperationException(Reason("query-unsigned"));

        var ranked = CastingMatcher.Match(pool, query, eExp, n);
        var withScores = ranked
            .Select(c => (c.CandidateId, Score: CastingMatcher.ScoreMicro(c, query)))
            .ToList();

        var builder = ImmutableArray.CreateBuilder<CastingProposal>(ranked.Length);
        for (var i = 0; i < ranked.Length; i++)
        {
            var c = ranked[i];
            var score = CastingMatcher.ScoreMicro(c, query);
            var alt = BestAlternative(withScores, c.CandidateId);
            var counterfactual = $"{Ns}|cand:{c.CandidateId}|score:{score}|alt:{alt}";
            var draft = new CastingProposal(
                Schema: CastingProposal.SchemaTag,
                PoolHashBlake2b: pool.PoolHashBlake2b,
                QueryId: query.QueryId,
                CandidateId: c.CandidateId,
                ScoreMicro: score,
                CounterfactualReason: counterfactual,
                NeverGatesDeterminism: true,
                ProposalHashBlake2b: "",
                SignatureHex: "");
            builder.Add(Sign(draft, d, n));
        }
        return builder.ToImmutable();
    }

    private static string BestAlternative(List<(string CandidateId, long Score)> all, string selfId)
    {
        (string CandidateId, long Score)? best = null;
        foreach (var t in all)
        {
            if (string.Equals(t.CandidateId, selfId, StringComparison.Ordinal)) continue;
            if (best is null
                || t.Score > best.Value.Score
                || (t.Score == best.Value.Score && StringComparer.Ordinal.Compare(t.CandidateId, best.Value.CandidateId) < 0))
            {
                best = t;
            }
        }
        return best is null ? "none" : best.Value.CandidateId;
    }

    private static byte[] CanonicalJson(CastingProposal p)
    {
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

    private static CastingProposal Sign(CastingProposal p, BigInteger d, BigInteger n)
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

    public static bool Verify(CastingProposal p, BigInteger eExp, BigInteger n)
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
