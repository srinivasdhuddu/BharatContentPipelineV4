// Bharat Cinema OS · Movie V1 Composer (universal — any movie).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.Dca.V1;
using SharedLibrary.Intelligence.EmergentScore.V1;
using SharedLibrary.Intelligence.EnvironmentScene.V1;
using SharedLibrary.Intelligence.Ets.V1;
using SharedLibrary.Intelligence.Nes.V1;
using SharedLibrary.Intelligence.Performance.V1;
using SharedLibrary.Intelligence.PillarBoundary.V1;
using SharedLibrary.Intelligence.SymbolicVfx.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Movie.V1;

public static class MovieComposer
{
    public const string Ns = "cinema.movie.composition";

    public static MovieComposition Compose(
        string movieId,
        EmergentStoryArc                            nesArc,
        CameraAttentionSchedule                     dcaSchedule,
        EtsTimeline                                 etsTimeline,
        IReadOnlyList<PerformanceBundle>            performanceBundles,
        IReadOnlyList<EnvironmentNarrativeSnapshot> envSnapshots,
        IReadOnlyList<RviEmission>                  rviEmissions,
        IReadOnlyList<EmotionalScoreDirective>      scoreDirectives,
        CrossGenreVerdict                           crossGenreVerdict,
        EpisodicReceiptSync                         erseSync,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(movieId)) throw new InvalidOperationException(Reason("movie-id-blank"));
        if (nesArc is null) throw new InvalidOperationException(Reason("nes-null"));
        if (dcaSchedule is null) throw new InvalidOperationException(Reason("dca-null"));
        if (etsTimeline is null) throw new InvalidOperationException(Reason("ets-null"));
        if (crossGenreVerdict is null) throw new InvalidOperationException(Reason("verdict-null"));
        if (erseSync is null) throw new InvalidOperationException(Reason("erse-null"));
        if (performanceBundles is null || performanceBundles.Count == 0) throw new InvalidOperationException(Reason("perf-empty"));
        if (envSnapshots is null || envSnapshots.Count == 0) throw new InvalidOperationException(Reason("env-empty"));
        if (rviEmissions is null || rviEmissions.Count == 0) throw new InvalidOperationException(Reason("rvi-empty"));
        if (scoreDirectives is null || scoreDirectives.Count == 0) throw new InvalidOperationException(Reason("score-empty"));

        if (!NesEmergenceEngine.Verify(nesArc, eExp, n))         throw new InvalidOperationException(Reason("nes-unverified"));
        if (!DcaAttentionScheduler.Verify(dcaSchedule, eExp, n)) throw new InvalidOperationException(Reason("dca-unverified"));
        if (!EtsScalingEngine.Verify(etsTimeline, eExp, n))      throw new InvalidOperationException(Reason("ets-unverified"));
        if (!CrossGenreEngine.Verify(crossGenreVerdict, eExp, n))
            throw new InvalidOperationException(Reason("verdict-unverified"));
        if (!crossGenreVerdict.AllFiveOk)
            throw new InvalidOperationException(Reason("verdict-not-all-five-ok"));
        if (!EpisodicReceiptSyncSigner.Verify(erseSync, eExp, n))
            throw new InvalidOperationException(Reason("erse-unverified"));

        foreach (var p in performanceBundles)
            if (!PerformanceBundleSigner.Verify(p, eExp, n)) throw new InvalidOperationException(Reason($"perf-unverified|{p?.BeatId}"));
        foreach (var e in envSnapshots)
            if (!EnvironmentNarrativeSnapshotSigner.Verify(e, eExp, n)) throw new InvalidOperationException(Reason($"env-unverified|{e?.BeatId}"));
        foreach (var r in rviEmissions)
            if (!RviEmissionSigner.Verify(r, eExp, n)) throw new InvalidOperationException(Reason($"rvi-unverified|{r?.BeatId}"));
        foreach (var sd in scoreDirectives)
            if (!EmergentScoreEngine.Verify(sd, eExp, n)) throw new InvalidOperationException(Reason($"score-unverified"));

        var beatCount = nesArc.Beats.Count;
        if (dcaSchedule.Cues.Count < beatCount)
            throw new InvalidOperationException(Reason($"dca-beat-undercoverage|cues={dcaSchedule.Cues.Count}|nes={beatCount}"));

        if (!string.Equals(crossGenreVerdict.MovieId, movieId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason($"verdict-movie-id-mismatch|verdict={crossGenreVerdict.MovieId}|expected={movieId}"));

        var perfHashes  = performanceBundles.Select(p => p.BundleHashBlake2bHex).OrderBy(s => s, StringComparer.Ordinal).ToList();
        var envHashes   = envSnapshots.Select(e => e.SnapshotHashBlake2bHex).OrderBy(s => s, StringComparer.Ordinal).ToList();
        var rviHashes   = rviEmissions.Select(r => r.EmissionHashBlake2bHex).OrderBy(s => s, StringComparer.Ordinal).ToList();
        var scoreHashes = scoreDirectives.Select(s => s.DirectiveHashBlake2bHex).OrderBy(s => s, StringComparer.Ordinal).ToList();

        var reasons = new List<string>
        {
            $"{Ns}/movie={movieId}|beats={beatCount}",
            $"{Ns}/nes={nesArc.ArcHashBlake2bHex}|dca={dcaSchedule.ScheduleHashBlake2bHex}|ets={etsTimeline.TimelineHashBlake2bHex}",
            $"{Ns}/perf={perfHashes.Count}|env={envHashes.Count}|rvi={rviHashes.Count}|score={scoreHashes.Count}",
            $"{Ns}/verdict={crossGenreVerdict.VerdictHashBlake2bHex}|avgBeauty={crossGenreVerdict.AverageBeauty:F3}|reuse={crossGenreVerdict.CrossGenreReuseRatio:F3}",
            $"{Ns}/erse-root={erseSync.EpisodicRootHashBlake2bHex}|receipts={erseSync.Receipts.Count}",
            $"{Ns}/all-five-ok=true|substrates-verified=10",
        };

        var draft = new MovieComposition(
            Schema:                       MovieComposition.SchemaTag,
            MovieId:                      movieId,
            NesArcHashHex:                nesArc.ArcHashBlake2bHex,
            DcaScheduleHashHex:           dcaSchedule.ScheduleHashBlake2bHex,
            EtsTimelineHashHex:           etsTimeline.TimelineHashBlake2bHex,
            PerformanceBundleHashes:      perfHashes,
            EnvironmentSnapshotHashes:    envHashes,
            RviEmissionHashes:            rviHashes,
            EmergentScoreDirectiveHashes: scoreHashes,
            CrossGenreVerdictHashHex:     crossGenreVerdict.VerdictHashBlake2bHex,
            ErseEpisodicRootHex:          erseSync.EpisodicRootHashBlake2bHex,
            BeatCount:                    beatCount,
            ReasonTrace:                  reasons,
            CompositionHashBlake2bHex:    "",
            SignatureHex:                 "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            CompositionHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex              = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MovieComposition c, BigInteger eExp, BigInteger n)
    {
        if (c is null) return false;
        if (c.Schema != MovieComposition.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(c.MovieId)) return false;
        if (c.BeatCount < MovieComposition.MinBeatCount) return false;
        if (c.ReasonTrace is null || c.ReasonTrace.Count < MovieComposition.MinReasonTraceCount) return false;
        if (c.NesArcHashHex?.Length      != MovieComposition.HashHexBytes) return false;
        if (c.DcaScheduleHashHex?.Length != MovieComposition.HashHexBytes) return false;
        if (c.EtsTimelineHashHex?.Length != MovieComposition.HashHexBytes) return false;
        if (c.CrossGenreVerdictHashHex?.Length != MovieComposition.HashHexBytes) return false;
        if (c.ErseEpisodicRootHex?.Length      != MovieComposition.HashHexBytes) return false;
        if (c.PerformanceBundleHashes is null || c.PerformanceBundleHashes.Count == 0) return false;
        if (c.EnvironmentSnapshotHashes is null || c.EnvironmentSnapshotHashes.Count == 0) return false;
        if (c.RviEmissionHashes is null || c.RviEmissionHashes.Count == 0) return false;
        if (c.EmergentScoreDirectiveHashes is null || c.EmergentScoreDirectiveHashes.Count == 0) return false;
        if (!IsCanonicallySorted(c.PerformanceBundleHashes)) return false;
        if (!IsCanonicallySorted(c.EnvironmentSnapshotHashes)) return false;
        if (!IsCanonicallySorted(c.RviEmissionHashes)) return false;
        if (!IsCanonicallySorted(c.EmergentScoreDirectiveHashes)) return false;

        var draft = c with { CompositionHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.CompositionHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(c.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static bool IsCanonicallySorted(IReadOnlyList<string> xs)
    {
        for (int i = 1; i < xs.Count; i++)
            if (string.CompareOrdinal(xs[i - 1], xs[i]) > 0) return false;
        return true;
    }

    private static byte[] Canonical(MovieComposition c)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",  c.Schema);
            w.WriteString("movie",   c.MovieId);
            w.WriteString("nes",     c.NesArcHashHex);
            w.WriteString("dca",     c.DcaScheduleHashHex);
            w.WriteString("ets",     c.EtsTimelineHashHex);
            w.WriteString("verdict", c.CrossGenreVerdictHashHex);
            w.WriteString("erse",    c.ErseEpisodicRootHex);
            w.WriteNumber("beats",   c.BeatCount);
            WriteArr(w, "perf",  c.PerformanceBundleHashes);
            WriteArr(w, "env",   c.EnvironmentSnapshotHashes);
            WriteArr(w, "rvi",   c.RviEmissionHashes);
            WriteArr(w, "score", c.EmergentScoreDirectiveHashes);
            WriteArr(w, "reasons", c.ReasonTrace);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static void WriteArr(Utf8JsonWriter w, string key, IReadOnlyList<string> xs)
    {
        w.WriteStartArray(key);
        foreach (var s in xs) w.WriteStringValue(s);
        w.WriteEndArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
