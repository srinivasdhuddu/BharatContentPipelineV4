// Bharat Cinema OS · BRF Cross-Genre Engine (universal — any movie).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.GenrePolicy.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Brf.V1;

public static class CrossGenreEngine
{
    public const string Ns = "cinema.world.brf.crossgenre";

    public static CrossGenreVerdict Evaluate(
        string movieId,
        IReadOnlyList<MovieFrame> frames,
        IReadOnlyList<BrfResonanceLink> links,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(movieId)) throw new InvalidOperationException(Reason("movie-id-blank"));
        if (frames is null || frames.Count == 0) throw new InvalidOperationException(Reason("no-frames"));
        foreach (var f in frames)
        {
            if (!BeautyFrameSigner.Verify(f.Beauty, eExp, n)) throw new InvalidOperationException(Reason("frame-beauty-unverified"));
            if (!BrfActivationKernel.Verify(f.Activation, eExp, n)) throw new InvalidOperationException(Reason("frame-activation-unverified"));
        }
        links ??= Array.Empty<BrfResonanceLink>();
        foreach (var l in links)
            if (!BrfResonanceLinkSigner.Verify(l, eExp, n))
                throw new InvalidOperationException(Reason("link-unverified"));

        var distinctArchetypes = frames.Select(f => f.Archetype).Distinct().Count();
        var archetypeCeilingOk = distinctArchetypes <= CrossGenreVerdict.ArchetypeHardCeiling;

        var byArch = frames
            .GroupBy(f => f.Archetype)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Genre).Distinct().Count());
        var sharedArch = byArch.Count(kv => kv.Value >= 2);
        double reuseRatio = distinctArchetypes == 0 ? 0.0 : (double)sharedArch / distinctArchetypes;
        var crossGenreReuseOk = reuseRatio >= CrossGenreVerdict.CrossGenreReuseTarget;

        var avgBeauty = BeautyFrameSigner.AverageBeauty(frames.Select(f => f.Beauty).ToList());
        var beautyAverageOk = avgBeauty >= CrossGenreVerdict.BeautyAverageTarget;

        var liminalCoverageOk = true;
        foreach (var grp in frames.GroupBy(f => f.Genre))
        {
            var modes = grp.Select(f => f.Activation.Mode).ToHashSet();
            if (!modes.Contains(LiminalActivationMode.Liminal) || !modes.Contains(LiminalActivationMode.Archetypal))
            {
                liminalCoverageOk = false;
                break;
            }
        }

        var distinctLokas = frames.Select(f => f.Anchor).Distinct().Count();
        var density = distinctLokas == 0 ? 0.0 : (double)links.Count / distinctLokas;
        var resonanceDensityOk = density >= CrossGenreVerdict.ResonanceDensityTarget;

        var all = archetypeCeilingOk && crossGenreReuseOk && beautyAverageOk && liminalCoverageOk && resonanceDensityOk;

        var reasons = new List<string>
        {
            $"{Ns}/archetypes={distinctArchetypes}<=24:{archetypeCeilingOk}",
            $"{Ns}/cross-genre-reuse={reuseRatio:F4}>=0.60:{crossGenreReuseOk}",
            $"{Ns}/avg-beauty={avgBeauty:F4}>=0.65:{beautyAverageOk}",
            $"{Ns}/liminal-coverage={liminalCoverageOk}",
            $"{Ns}/resonance-density={density:F4}>=0.50:{resonanceDensityOk}",
            $"{Ns}/all-five={all}",
        };

        var draft = new CrossGenreVerdict(
            Schema:                  CrossGenreVerdict.SchemaTag,
            MovieId:                 movieId,
            FrameCount:              frames.Count,
            DistinctArchetypeCount:  distinctArchetypes,
            CrossGenreReuseRatio:    reuseRatio,
            AverageBeauty:           avgBeauty,
            DistinctLokaCount:       distinctLokas,
            ResonanceLinkCount:      links.Count,
            ResonanceDensity:        density,
            ArchetypeCeilingOk:      archetypeCeilingOk,
            CrossGenreReuseOk:       crossGenreReuseOk,
            BeautyAverageOk:         beautyAverageOk,
            LiminalCoverageOk:       liminalCoverageOk,
            ResonanceDensityOk:      resonanceDensityOk,
            AllFiveOk:               all,
            ReasonTrace:             reasons,
            VerdictHashBlake2bHex:   "",
            SignatureHex:            "");
        var bytes = Canonical(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            VerdictHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex          = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CrossGenreVerdict v, BigInteger eExp, BigInteger n)
    {
        if (v is null) return false;
        if (v.Schema != CrossGenreVerdict.SchemaTag) return false;
        if (v.ReasonTrace is null || v.ReasonTrace.Count < CrossGenreVerdict.MinReasonTraceCount) return false;
        var draft = v with { VerdictHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), v.VerdictHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(v.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(CrossGenreVerdict v)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", v.Schema);
            w.WriteString("movie",  v.MovieId);
            w.WriteNumber("fc",     v.FrameCount);
            w.WriteNumber("ac",     v.DistinctArchetypeCount);
            w.WriteNumber("crr",    v.CrossGenreReuseRatio);
            w.WriteNumber("ab",     v.AverageBeauty);
            w.WriteNumber("lc",     v.DistinctLokaCount);
            w.WriteNumber("rl",     v.ResonanceLinkCount);
            w.WriteNumber("rd",     v.ResonanceDensity);
            w.WriteBoolean("a1",    v.ArchetypeCeilingOk);
            w.WriteBoolean("a2",    v.CrossGenreReuseOk);
            w.WriteBoolean("a3",    v.BeautyAverageOk);
            w.WriteBoolean("a4",    v.LiminalCoverageOk);
            w.WriteBoolean("a5",    v.ResonanceDensityOk);
            w.WriteBoolean("all",   v.AllFiveOk);
            w.WriteStartArray("reasons");
            foreach (var r in v.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
