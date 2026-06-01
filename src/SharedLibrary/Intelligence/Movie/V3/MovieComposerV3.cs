// Bharat Cinema OS · Universal Movie V3 composer.
// Heart-binding contract: any MovieId, any verified V2, request, and plan.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Movie.V2;
using SharedLibrary.Intelligence.Upc.V1.Compile;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Movie.V3;

public static class MovieComposerV3
{
    public const string Ns = "cinema.movie.composition.v3";

    /// <summary>
    /// Universal binding: any V2 full-pillar fold + the source CinemaOsRequest
    /// + the UpcCompiledPerformancePlan compiled from that request.
    /// Fail-closed on:
    ///   - v2 unverified
    ///   - request unsigned / unverified
    ///   - plan unverified
    ///   - plan.SourceRequestHashBlake2b != request.RequestHashBlake2b
    ///   - movieId.Trim() empty OR mismatches v2.MovieId (consistency)
    /// </summary>
    public static MovieCompositionV3 Compose(
        string                      movieId,
        MovieCompositionV2          v2,
        CinemaOsRequest             request,
        UpcCompiledPerformancePlan  plan,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(movieId))
            throw new InvalidOperationException(Reason("movie-id-empty"));
        if (v2      is null) throw new InvalidOperationException(Reason("v2-null"));
        if (request is null) throw new InvalidOperationException(Reason("request-null"));
        if (plan    is null) throw new InvalidOperationException(Reason("plan-null"));

        if (!string.Equals(movieId, v2.MovieId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason(
                $"movie-id-v2-mismatch|movie={movieId}|v2={v2.MovieId}"));

        if (!MovieComposerV2.Verify(v2, eExp, n))
            throw new InvalidOperationException(Reason("v2-unverified"));

        if (string.IsNullOrEmpty(request.RequestHashBlake2b) || string.IsNullOrEmpty(request.SignatureHex))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (!CinemaOsRequestSigner.Verify(request, eExp, n))
            throw new InvalidOperationException(Reason("request-unverified"));

        if (!UpcPerformancePlanCompiler.Verify(plan, eExp, n))
            throw new InvalidOperationException(Reason("plan-unverified"));

        if (!string.Equals(plan.SourceRequestHashBlake2b, request.RequestHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason(
                $"plan-source-request-mismatch|plan={plan.SourceRequestHashBlake2b}|request={request.RequestHashBlake2b}"));

        var reasons = new List<string>
        {
            $"{Ns}/movie={movieId}|job={request.JobId}",
            $"{Ns}/v2={v2.CompositionV2HashBlake2bHex}",
            $"{Ns}/request={request.RequestHashBlake2b}|story={request.StoryCategory}|lane={request.NativityLane}",
            $"{Ns}/upc-compile={plan.CompileHashBlake2b}|reasons={plan.ReasonTraceHashBlake2b}",
            $"{Ns}/upc-counterfactual={plan.Counterfactual.CounterfactualReasonTraceHashBlake2b}|axis={plan.Counterfactual.InvertedAxis}",
            $"{Ns}/heart-bound=true|universal=true|architectural-fork-guard=passed",
        };

        var draft = new MovieCompositionV3(
            Schema:                      MovieCompositionV3.SchemaTag,
            MovieId:                     movieId,
            V2CompositionHashHex:        v2.CompositionV2HashBlake2bHex,
            SourceRequestHashHex:        request.RequestHashBlake2b,
            UpcCompileHashHex:           plan.CompileHashBlake2b,
            UpcReasonTraceHashHex:       plan.ReasonTraceHashBlake2b,
            UpcCounterfactualHashHex:    plan.Counterfactual.CounterfactualReasonTraceHashBlake2b,
            ReasonTrace:                 reasons,
            CompositionV3HashBlake2bHex: "",
            SignatureHex:                "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            CompositionV3HashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex                = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MovieCompositionV3 c, BigInteger eExp, BigInteger n)
    {
        if (c is null) return false;
        if (c.Schema != MovieCompositionV3.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(c.MovieId)) return false;
        if (c.V2CompositionHashHex?.Length        != MovieCompositionV3.HashHexBytes) return false;
        if (c.SourceRequestHashHex?.Length        != MovieCompositionV3.HashHexBytes) return false;
        if (c.UpcCompileHashHex?.Length           != MovieCompositionV3.HashHexBytes) return false;
        if (c.UpcReasonTraceHashHex?.Length       != MovieCompositionV3.HashHexBytes) return false;
        if (c.UpcCounterfactualHashHex?.Length    != MovieCompositionV3.HashHexBytes) return false;
        if (c.CompositionV3HashBlake2bHex?.Length != MovieCompositionV3.HashHexBytes) return false;
        if (c.ReasonTrace is null || c.ReasonTrace.Count < MovieCompositionV3.MinReasonTraceCount) return false;
        if (string.Equals(c.UpcReasonTraceHashHex, c.UpcCounterfactualHashHex, StringComparison.OrdinalIgnoreCase))
            return false;

        var draft = c with { CompositionV3HashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.CompositionV3HashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(c.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(MovieCompositionV3 c)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",  c.Schema);
            w.WriteString("movie",   c.MovieId);
            w.WriteString("v2",      c.V2CompositionHashHex);
            w.WriteString("request", c.SourceRequestHashHex);
            w.WriteString("upc",     c.UpcCompileHashHex);
            w.WriteString("upc-rt",  c.UpcReasonTraceHashHex);
            w.WriteString("upc-cf",  c.UpcCounterfactualHashHex);
            w.WriteStartArray("reasons");
            foreach (var r in c.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
