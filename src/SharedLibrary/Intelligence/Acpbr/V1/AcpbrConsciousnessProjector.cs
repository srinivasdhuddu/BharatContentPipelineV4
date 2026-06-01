// Bharat Cinema OS · Tier 8.1 · ACPBR (E50) Audience Consciousness Projector.
// Deterministic per-beat projection from a signed MovieComposition.
// Closed-form (Blake2b-keyed), no LLM, no ML — same honesty pattern as BRF/CMS.
// Retires substitution debt D12 at the architectural-contract level: future
// learned audience predictors swap in BEHIND the same signed receipt shape.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public static class AcpbrConsciousnessProjector
{
    public const string Ns = "cinema.acpbr.consciousness";

    /// <summary>
    /// Tier 8.2 — ENS-grounded projection. Channel values are derived from
    /// the signed per-beat <see cref="EnsEmotionalTensor"/> via fixed
    /// closed-form combinators (no LLM, no ML). A small deterministic
    /// Blake2b-keyed perturbation in [-0.05, +0.05] preserves cross-beat
    /// uniqueness without overwhelming the semantic signal.
    /// Fail-closed: refuses unverified movie, unverified ENS, beat-id
    /// mismatch, or beat-id outside movie BeatCount range.
    /// </summary>
    public static AcpbrAudienceConsciousnessTensor ProjectFromEns(
        MovieComposition    movie,
        long                beatId,
        EnsEmotionalTensor  ens,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (movie is null) throw new InvalidOperationException(Reason("movie-null"));
        if (ens   is null) throw new InvalidOperationException(Reason("ens-null"));
        if (string.IsNullOrWhiteSpace(movie.MovieId)) throw new InvalidOperationException(Reason("movie-id-blank"));
        if (beatId < 0)                throw new InvalidOperationException(Reason($"beat-id-negative|beat={beatId}"));
        if (beatId >= movie.BeatCount) throw new InvalidOperationException(Reason($"beat-id-out-of-range|beat={beatId}|count={movie.BeatCount}"));
        if (!MovieComposer.Verify(movie, eExp, n))                  throw new InvalidOperationException(Reason("movie-unverified"));
        if (!EnsEmotionalTensorSigner.Verify(ens, eExp, n))         throw new InvalidOperationException(Reason("ens-unverified"));
        if (!string.Equals(ens.BeatId, beatId.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))
            throw new InvalidOperationException(Reason($"ens-beat-mismatch|ens={ens.BeatId}|beat={beatId}"));

        // ---- semantic ENS→consciousness combinators (locked, closed-form) ----
        // attention  ← max(tension, war-pressure)
        // awe        ← awe
        // catharsis  ← grief × hope                (transformation of suffering)
        // empathy    ← (divinity + intimacy) / 2
        // fear       ← fear
        // joy        ← hope × (1 - grief)
        // suspense   ← tension × (1 - hope)
        // surrender  ← divinity × intimacy
        var semantic = new[]
        {
            ("attention", Math.Max(ens.Tension, ens.WarPressure)),
            ("awe",       ens.Awe),
            ("catharsis", ens.Grief * ens.Hope),
            ("empathy",   (ens.Divinity + ens.Intimacy) * 0.5),
            ("fear",      ens.Fear),
            ("joy",       ens.Hope * (1.0 - ens.Grief)),
            ("suspense",  ens.Tension * (1.0 - ens.Hope)),
            ("surrender", ens.Divinity * ens.Intimacy),
        };

        var channels = new List<AcpbrChannel>(AcpbrAudienceConsciousnessTensor.ChannelCount);
        for (int i = 0; i < semantic.Length; i++)
        {
            var (name, baseValue) = semantic[i];
            var seed = $"{Ns}.ens|{movie.CompositionHashBlake2bHex}|{ens.TensorHashBlake2b}|beat={beatId}|ch={name}|idx={i}";
            var digest = Blake2bHash.Hash(Encoding.UTF8.GetBytes(seed), 32).Digest;
            ulong raw = 0;
            for (int b = 0; b < 8; b++) raw = (raw << 8) | digest[b];
            double jitter = (raw / (double)ulong.MaxValue) * 0.10 - 0.05; // [-0.05, +0.05]
            double value = Math.Clamp(baseValue + jitter, 0.0, 1.0);
            channels.Add(new AcpbrChannel(name, value));
        }

        var dominant = channels.OrderByDescending(c => c.Value)
                               .ThenBy(c => c.Name, StringComparer.Ordinal)
                               .First();

        var reasons = new List<string>
        {
            $"{Ns}/movie={movie.MovieId}|beat={beatId}|movie-hash={movie.CompositionHashBlake2bHex}",
            $"{Ns}/ens-bound|ens-hash={ens.TensorHashBlake2b}|ens-beat={ens.BeatId}",
            $"{Ns}/channels={channels.Count}|canonical=8|grounding=ens-semantic",
            $"{Ns}/dominant={dominant.Name}|value={dominant.Value.ToString("F6", CultureInfo.InvariantCulture)}",
            $"{Ns}/projection=closed-form|kernel=ens+blake2b-jitter|deterministic=true|jitter=±0.05",
        };

        var draft = new AcpbrAudienceConsciousnessTensor(
            Schema:                AcpbrAudienceConsciousnessTensor.SchemaTag,
            MovieId:               movie.MovieId,
            BeatId:                beatId,
            Channels:              channels,
            DominantChannelName:   dominant.Name,
            DominantChannelValue:  dominant.Value,
            ReasonTrace:           reasons,
            SourceMovieHashHex:    movie.CompositionHashBlake2bHex,
            TensorHashBlake2bHex:  "",
            SignatureHex:          "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            TensorHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static AcpbrAudienceConsciousnessTensor Project(
        MovieComposition movie,
        long             beatId,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (movie is null)             throw new InvalidOperationException(Reason("movie-null"));
        if (string.IsNullOrWhiteSpace(movie.MovieId)) throw new InvalidOperationException(Reason("movie-id-blank"));
        if (beatId < 0)                throw new InvalidOperationException(Reason($"beat-id-negative|beat={beatId}"));
        if (beatId >= movie.BeatCount) throw new InvalidOperationException(Reason($"beat-id-out-of-range|beat={beatId}|count={movie.BeatCount}"));
        if (!MovieComposer.Verify(movie, eExp, n)) throw new InvalidOperationException(Reason("movie-unverified"));

        var movieHashBytes = Convert.FromHexString(movie.CompositionHashBlake2bHex);
        var channels = new List<AcpbrChannel>(AcpbrAudienceConsciousnessTensor.ChannelCount);
        for (int i = 0; i < AcpbrAudienceConsciousnessTensor.ChannelCount; i++)
        {
            var name = AcpbrAudienceConsciousnessTensor.CanonicalChannelNames[i];
            var seed = $"{Ns}|{movie.CompositionHashBlake2bHex}|beat={beatId}|ch={name}|idx={i}";
            var digest = Blake2bHash.Hash(Encoding.UTF8.GetBytes(seed), 32).Digest;
            // First 8 bytes → u64 → [0,1].
            ulong raw = 0;
            for (int b = 0; b < 8; b++) raw = (raw << 8) | digest[b];
            double value = raw / (double)ulong.MaxValue;
            channels.Add(new AcpbrChannel(name, value));
        }

        var dominant = channels.OrderByDescending(c => c.Value)
                               .ThenBy(c => c.Name, StringComparer.Ordinal)
                               .First();

        var reasons = new List<string>
        {
            $"{Ns}/movie={movie.MovieId}|beat={beatId}|movie-hash={movie.CompositionHashBlake2bHex}",
            $"{Ns}/channels={channels.Count}|canonical=8",
            $"{Ns}/dominant={dominant.Name}|value={dominant.Value.ToString("F6", CultureInfo.InvariantCulture)}",
            $"{Ns}/projection=closed-form|kernel=blake2b-keyed|deterministic=true",
        };

        var draft = new AcpbrAudienceConsciousnessTensor(
            Schema:                AcpbrAudienceConsciousnessTensor.SchemaTag,
            MovieId:               movie.MovieId,
            BeatId:                beatId,
            Channels:              channels,
            DominantChannelName:   dominant.Name,
            DominantChannelValue:  dominant.Value,
            ReasonTrace:           reasons,
            SourceMovieHashHex:    movie.CompositionHashBlake2bHex,
            TensorHashBlake2bHex:  "",
            SignatureHex:          "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            TensorHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AcpbrAudienceConsciousnessTensor t, BigInteger eExp, BigInteger n)
    {
        if (t is null) return false;
        if (t.Schema != AcpbrAudienceConsciousnessTensor.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(t.MovieId)) return false;
        if (t.BeatId < 0) return false;
        if (t.Channels is null || t.Channels.Count != AcpbrAudienceConsciousnessTensor.ChannelCount) return false;
        if (t.ReasonTrace is null || t.ReasonTrace.Count < AcpbrAudienceConsciousnessTensor.MinReasonTraceCount) return false;
        if (t.SourceMovieHashHex?.Length    != AcpbrAudienceConsciousnessTensor.HashHexBytes) return false;
        if (t.TensorHashBlake2bHex?.Length  != AcpbrAudienceConsciousnessTensor.HashHexBytes) return false;
        // Channels must be canonically ordered + named.
        for (int i = 0; i < t.Channels.Count; i++)
        {
            if (t.Channels[i] is null) return false;
            if (!string.Equals(t.Channels[i].Name, AcpbrAudienceConsciousnessTensor.CanonicalChannelNames[i], StringComparison.Ordinal)) return false;
            if (t.Channels[i].Value < 0.0 || t.Channels[i].Value > 1.0) return false;
        }
        // Dominant must match channel-by-value (ordinal tie-break).
        var dom = t.Channels.OrderByDescending(c => c.Value)
                            .ThenBy(c => c.Name, StringComparer.Ordinal)
                            .First();
        if (!string.Equals(dom.Name, t.DominantChannelName, StringComparison.Ordinal)) return false;
        if (Math.Abs(dom.Value - t.DominantChannelValue) > 1e-12) return false;

        var draft = t with { TensorHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), t.TensorHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(t.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(AcpbrAudienceConsciousnessTensor t)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",         t.Schema);
            w.WriteString("movie",          t.MovieId);
            w.WriteNumber("beat",           t.BeatId);
            w.WriteString("movie-hash",     t.SourceMovieHashHex);
            w.WriteString("dominant-name",  t.DominantChannelName);
            w.WriteString("dominant-value", t.DominantChannelValue.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteStartArray("channels");
            foreach (var c in t.Channels)
            {
                w.WriteStartObject();
                w.WriteString("name",  c.Name);
                w.WriteString("value", c.Value.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("reasons");
            foreach (var r in t.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
