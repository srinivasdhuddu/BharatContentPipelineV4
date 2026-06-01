// Bharat Cinema OS · Tier 8.4 · Movie V5 composer — binds V4 + per-beat
// ACPBR consciousness array + per-beat ACPBR physics array.
// Fail-closed on:
//   - v4/v1 unverified
//   - v1.MovieId != v4.MovieId
//   - arrays length != v1.BeatCount
//   - any consciousness/physics receipt unverified
//   - consciousness[i].SourceMovieHashHex != v1.CompositionHashBlake2bHex
//   - consciousness[i].BeatId != i
//   - physics[i].SourceConsciousnessHashHex != consciousness[i].TensorHashBlake2bHex
//   - physics[i].BeatId != i

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Acpbr.V1;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V4;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Movie.V5;

public static class MovieComposerV5
{
    public const string Ns = "cinema.movie.composition.v5";

    public static MovieCompositionV5 Compose(
        MovieCompositionV4                                  v4,
        MovieComposition                                    v1,
        IReadOnlyList<AcpbrAudienceConsciousnessTensor>     consciousness,
        IReadOnlyList<AcpbrPhysicsBeyondRealismField>       physics,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (v4 is null) throw new InvalidOperationException(Reason("v4-null"));
        if (v1 is null) throw new InvalidOperationException(Reason("v1-null"));
        if (consciousness is null) throw new InvalidOperationException(Reason("consciousness-null"));
        if (physics       is null) throw new InvalidOperationException(Reason("physics-null"));

        if (!MovieComposerV4.Verify(v4, eExp, n)) throw new InvalidOperationException(Reason("v4-unverified"));
        if (!MovieComposer.Verify(v1, eExp, n))   throw new InvalidOperationException(Reason("v1-unverified"));
        if (!string.Equals(v1.MovieId, v4.MovieId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason($"movie-id-mismatch|v1={v1.MovieId}|v4={v4.MovieId}"));

        if (consciousness.Count != v1.BeatCount)
            throw new InvalidOperationException(Reason($"consciousness-count-mismatch|got={consciousness.Count}|expected={v1.BeatCount}"));
        if (physics.Count != v1.BeatCount)
            throw new InvalidOperationException(Reason($"physics-count-mismatch|got={physics.Count}|expected={v1.BeatCount}"));

        var cHashes = new List<string>((int)v1.BeatCount);
        var pHashes = new List<string>((int)v1.BeatCount);
        var arc     = new List<string>((int)v1.BeatCount);

        for (int i = 0; i < v1.BeatCount; i++)
        {
            var c = consciousness[i];
            var p = physics[i];
            if (c is null) throw new InvalidOperationException(Reason($"consciousness-null|beat={i}"));
            if (p is null) throw new InvalidOperationException(Reason($"physics-null|beat={i}"));
            if (!AcpbrConsciousnessProjector.Verify(c, eExp, n))
                throw new InvalidOperationException(Reason($"consciousness-unverified|beat={i}"));
            if (!AcpbrPhysicsBeyondRealismProjector.Verify(p, eExp, n))
                throw new InvalidOperationException(Reason($"physics-unverified|beat={i}"));
            if (c.BeatId != i)
                throw new InvalidOperationException(Reason($"consciousness-beat-misalign|beat={i}|got={c.BeatId}"));
            if (p.BeatId != i)
                throw new InvalidOperationException(Reason($"physics-beat-misalign|beat={i}|got={p.BeatId}"));
            if (!string.Equals(c.SourceMovieHashHex, v1.CompositionHashBlake2bHex, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason($"consciousness-movie-mismatch|beat={i}"));
            if (!string.Equals(p.SourceConsciousnessHashHex, c.TensorHashBlake2bHex, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason($"physics-consciousness-mismatch|beat={i}"));
            cHashes.Add(c.TensorHashBlake2bHex);
            pHashes.Add(p.FieldHashBlake2bHex);
            arc.Add(c.DominantChannelName);
        }

        var reasons = new List<string>
        {
            $"{Ns}/movie={v1.MovieId}|beats={v1.BeatCount}",
            $"{Ns}/v4={v4.CompositionV4HashBlake2bHex}",
            $"{Ns}/v1={v1.CompositionHashBlake2bHex}",
            $"{Ns}/acpbr-bound|consciousness-count={cHashes.Count}|physics-count={pHashes.Count}",
            $"{Ns}/dominant-arc-derived=true",
        };

        var draft = new MovieCompositionV5(
            Schema:                      MovieCompositionV5.SchemaTag,
            MovieId:                     v1.MovieId,
            V4CompositionHashHex:        v4.CompositionV4HashBlake2bHex,
            SourceV1MovieHashHex:        v1.CompositionHashBlake2bHex,
            BeatCount:                   v1.BeatCount,
            AcpbrConsciousnessHashes:    cHashes,
            AcpbrPhysicsHashes:          pHashes,
            DominantChannelArc:          arc,
            ReasonTrace:                 reasons,
            CompositionV5HashBlake2bHex: "",
            SignatureHex:                "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            CompositionV5HashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex                = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MovieCompositionV5 c, BigInteger eExp, BigInteger n)
    {
        if (c is null) return false;
        if (c.Schema != MovieCompositionV5.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(c.MovieId)) return false;
        if (c.V4CompositionHashHex?.Length        != MovieCompositionV5.HashHexBytes) return false;
        if (c.SourceV1MovieHashHex?.Length        != MovieCompositionV5.HashHexBytes) return false;
        if (c.CompositionV5HashBlake2bHex?.Length != MovieCompositionV5.HashHexBytes) return false;
        if (c.BeatCount < 0) return false;
        if (c.AcpbrConsciousnessHashes is null || c.AcpbrConsciousnessHashes.Count != c.BeatCount) return false;
        if (c.AcpbrPhysicsHashes       is null || c.AcpbrPhysicsHashes.Count       != c.BeatCount) return false;
        if (c.DominantChannelArc       is null || c.DominantChannelArc.Count       != c.BeatCount) return false;
        if (c.ReasonTrace is null || c.ReasonTrace.Count < MovieCompositionV5.MinReasonTraceCount) return false;
        foreach (var h in c.AcpbrConsciousnessHashes) if (h?.Length != MovieCompositionV5.HashHexBytes) return false;
        foreach (var h in c.AcpbrPhysicsHashes)       if (h?.Length != MovieCompositionV5.HashHexBytes) return false;
        foreach (var d in c.DominantChannelArc) if (string.IsNullOrEmpty(d)) return false;

        var draft = c with { CompositionV5HashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.CompositionV5HashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(c.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(MovieCompositionV5 c)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",   c.Schema);
            w.WriteString("movie",    c.MovieId);
            w.WriteString("v4",       c.V4CompositionHashHex);
            w.WriteString("v1",       c.SourceV1MovieHashHex);
            w.WriteNumber("beats",    c.BeatCount);
            w.WriteStartArray("consciousness");
            foreach (var h in c.AcpbrConsciousnessHashes) w.WriteStringValue(h);
            w.WriteEndArray();
            w.WriteStartArray("physics");
            foreach (var h in c.AcpbrPhysicsHashes) w.WriteStringValue(h);
            w.WriteEndArray();
            w.WriteStartArray("dominant-arc");
            foreach (var d in c.DominantChannelArc) w.WriteStringValue(d);
            w.WriteEndArray();
            w.WriteStartArray("reasons");
            foreach (var r in c.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
