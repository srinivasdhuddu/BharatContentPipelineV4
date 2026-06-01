// Bharat Cinema OS · E19.K4 — Casting matcher.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using SharedLibrary.Intelligence.Cast.V1.Candidate;
using SharedLibrary.Intelligence.Cast.V1.Pool;
using SharedLibrary.Intelligence.Cast.V1.Query;

namespace SharedLibrary.Intelligence.Cast.V1.Matcher;

public static class CastingMatcher
{
    public const string Ns = "cinema.cast.matcher";
    public const long AxisMatchMicro = 1_000_000L;

    public static long ScoreMicro(CastingCandidate c, CastingQuery q)
    {
        ArgumentNullException.ThrowIfNull(c);
        ArgumentNullException.ThrowIfNull(q);
        long s = 0;
        if (string.Equals(c.MorphologyTag, q.RequiredMorphologyTag, StringComparison.Ordinal)) s += AxisMatchMicro;
        if (string.Equals(c.VoiceTag, q.RequiredVoiceTag, StringComparison.Ordinal)) s += AxisMatchMicro;
        if (string.Equals(c.TemperamentTag, q.RequiredTemperamentTag, StringComparison.Ordinal)) s += AxisMatchMicro;
        return s;
    }

    public static ImmutableArray<CastingCandidate> Match(CastingPool pool, CastingQuery query, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(query);
        if (!CastingPoolSigner.Verify(pool, eExp, n)) throw new InvalidOperationException(Reason("pool-unsigned"));
        if (!CastingQuerySigner.Verify(query, eExp, n)) throw new InvalidOperationException(Reason("query-unsigned"));
        return pool.Candidates
            .Select(c => (c, score: ScoreMicro(c, query)))
            .Where(t => t.score >= 1)
            .OrderByDescending(t => t.score)
            .ThenBy(t => t.c.CandidateId, StringComparer.Ordinal)
            .Select(t => t.c)
            .ToImmutableArray();
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
