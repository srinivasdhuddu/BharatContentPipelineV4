// Bharat Cinema OS · Tier 7.5 · Movie V4 composer — binds V3 + signed
// PLE grammar audit packet for the request's nativity lane.
// Fail-closed on:
//   - v3 unverified
//   - request unverified / hash != v3.SourceRequestHashHex
//   - grammar packet unverified
//   - packet.Lane != request.NativityLane (lane-mismatch)

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Movie.V3;
using SharedLibrary.Intelligence.Ple.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Movie.V4;

public static class MovieComposerV4
{
    public const string Ns = "cinema.movie.composition.v4";

    public static MovieCompositionV4 Compose(
        MovieCompositionV3       v3,
        CinemaOsRequest          request,
        PleGrammarAuditPacket    grammar,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (v3      is null) throw new InvalidOperationException(Reason("v3-null"));
        if (request is null) throw new InvalidOperationException(Reason("request-null"));
        if (grammar is null) throw new InvalidOperationException(Reason("grammar-null"));

        if (!MovieComposerV3.Verify(v3, eExp, n))
            throw new InvalidOperationException(Reason("v3-unverified"));
        if (!CinemaOsRequestSigner.Verify(request, eExp, n))
            throw new InvalidOperationException(Reason("request-unverified"));
        if (!string.Equals(v3.SourceRequestHashHex, request.RequestHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason(
                $"v3-request-mismatch|v3={v3.SourceRequestHashHex}|request={request.RequestHashBlake2b}"));
        if (!PleGrammarAuditor.Verify(grammar, eExp, n))
            throw new InvalidOperationException(Reason("grammar-unverified"));
        if (grammar.Lane != request.NativityLane)
            throw new InvalidOperationException(Reason(
                $"grammar-lane-mismatch|grammar={grammar.LaneTag}|request={request.NativityLane.Tag()}"));

        var reasons = new List<string>
        {
            $"{Ns}/movie={v3.MovieId}",
            $"{Ns}/v3={v3.CompositionV3HashBlake2bHex}",
            $"{Ns}/grammar={grammar.PacketHashBlake2bHex}|lane={grammar.LaneTag}",
            $"{Ns}/lane-bound=true|rules={grammar.RuleCount}",
        };

        var draft = new MovieCompositionV4(
            Schema:                      MovieCompositionV4.SchemaTag,
            MovieId:                     v3.MovieId,
            V3CompositionHashHex:        v3.CompositionV3HashBlake2bHex,
            GrammarPacketHashHex:        grammar.PacketHashBlake2bHex,
            LaneTag:                     grammar.LaneTag,
            LaneOrdinal:                 grammar.LaneOrdinal,
            ReasonTrace:                 reasons,
            CompositionV4HashBlake2bHex: "",
            SignatureHex:                "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            CompositionV4HashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex                = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MovieCompositionV4 c, BigInteger eExp, BigInteger n)
    {
        if (c is null) return false;
        if (c.Schema != MovieCompositionV4.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(c.MovieId)) return false;
        if (c.V3CompositionHashHex?.Length        != MovieCompositionV4.HashHexBytes) return false;
        if (c.GrammarPacketHashHex?.Length        != MovieCompositionV4.HashHexBytes) return false;
        if (c.CompositionV4HashBlake2bHex?.Length != MovieCompositionV4.HashHexBytes) return false;
        if (string.IsNullOrEmpty(c.LaneTag)) return false;
        if (c.ReasonTrace is null || c.ReasonTrace.Count < MovieCompositionV4.MinReasonTraceCount) return false;

        var draft = c with { CompositionV4HashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.CompositionV4HashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(c.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(MovieCompositionV4 c)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",   c.Schema);
            w.WriteString("movie",    c.MovieId);
            w.WriteString("v3",       c.V3CompositionHashHex);
            w.WriteString("grammar",  c.GrammarPacketHashHex);
            w.WriteString("lane-tag", c.LaneTag);
            w.WriteNumber("lane-ord", c.LaneOrdinal);
            w.WriteStartArray("reasons");
            foreach (var r in c.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
