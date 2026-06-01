// Bharat Cinema OS · N9 sub-step N9.6 · KaranaVerbBaker.
//
// Pure-static deterministic bake of an Indic acting verb to a
// signed PoseTrackBundle. v0 derives each channel value from
// Blake2b — the shape is correct, the artistic content
// (Natyashastra-authored blendshape values) is brother's I3
// work. Honest stub-with-real-determinism.
//
// Charter Rule 13: only StepCount / ChannelCount on surfaces.
// Charter Rule 4: every multiply-add rounded to 1e-6 ToEven.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Kvl.V1.Library;

public static class KaranaVerbBaker
{
    public const string Ns     = "cinema.kvl";
    public const int    PoseHz = 60; // locked v0 sampling rate

    public static PoseTrackBundle Bake(
        KaranaVerbManifest   manifest,
        CharacterProportions proportions,
        string               verbId,
        int                  intensityBp,
        int                  durationMilli,
        string               sceneNodeId,
        long                 seed)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(proportions);
        if (string.IsNullOrEmpty(manifest.ManifestHashBlake2b))
            throw new InvalidOperationException(Reason("manifest-unsigned"));
        if (string.IsNullOrEmpty(proportions.ProportionsHashBlake2b))
            throw new InvalidOperationException(Reason("proportions-unsigned"));
        if (string.IsNullOrWhiteSpace(sceneNodeId))
            throw new InvalidOperationException(Reason("scene-node-id-empty"));

        // Find template in manifest.
        var templates = KaranaVerbManifestSigner.TryParseTemplates(manifest.TemplatesCsv);
        KaranaVerbTemplate? template = null;
        foreach (var t in templates)
            if (string.Equals(t.VerbId, verbId, StringComparison.Ordinal)) { template = t; break; }
        if (template is null)
            throw new InvalidOperationException(Reason("verb-not-in-manifest"));

        if (!KaranaVerbCatalogue.IsImplemented(verbId))
            throw new InvalidOperationException(Reason("verb-not-implemented"));

        if (!CharacterProportionsSigner.IsPermitted(proportions, verbId))
            throw new InvalidOperationException(Reason("verb-not-permitted-for-character"));

        if (intensityBp < template.IntensityMinBp || intensityBp > template.IntensityMaxBp)
            throw new InvalidOperationException(Reason("intensity-out-of-template-range"));
        if (durationMilli < template.DurationMinMilli || durationMilli > template.DurationMaxMilli)
            throw new InvalidOperationException(Reason("duration-out-of-template-range"));

        // StepCount = ceil(durationMilli * PoseHz / 1000).
        var stepCount       = (int)(((long)durationMilli * PoseHz + 999) / 1000);
        var channelCount    = template.BlendshapeCount + template.SkeletonChannelCount;
        var poseSampleCount = stepCount * channelCount;
        if (stepCount <= 0 || channelCount <= 0 || poseSampleCount <= 0)
            throw new InvalidOperationException(Reason("sample-count-non-positive"));

        var prefix = BuildDigestPrefix(
            manifest.ManifestHashBlake2b,
            proportions.ProportionsHashBlake2b,
            verbId, intensityBp, durationMilli, seed);

        var intensityScale = Math.Round(intensityBp / 10000.0, 6, MidpointRounding.ToEven);

        var bytes = new byte[poseSampleCount * sizeof(int)];
        var idx = 0;
        for (var step = 0; step < stepCount; step++)
        for (var ch = 0; ch < channelCount; ch++)
        {
            var digest = ChannelDigest(prefix, step, ch);
            var raw    = Math.Round((digest[0] / 127.5) - 1.0, 6, MidpointRounding.ToEven);
            var scaled = Math.Round(raw * intensityScale, 6, MidpointRounding.ToEven);
            if (scaled >  1.0) scaled =  1.0;
            if (scaled < -1.0) scaled = -1.0;
            var q = (int)Math.Round(scaled * 1_000_000.0, MidpointRounding.ToEven);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(idx * sizeof(int), sizeof(int)), q);
            idx++;
        }
        var poseTrackHash = Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);

        return PoseTrackBundleSigner.Assemble(
            sceneNodeId:            sceneNodeId,
            manifestHashBlake2b:    manifest.ManifestHashBlake2b,
            proportionsHashBlake2b: proportions.ProportionsHashBlake2b,
            verbId:                 verbId,
            intensityBp:            intensityBp,
            durationMilli:          durationMilli,
            seed:                   seed,
            stepCount:              stepCount,
            channelCount:           channelCount,
            poseSampleCount:        poseSampleCount,
            poseTrackHashBlake2b:   poseTrackHash);
    }

    private static byte[] BuildDigestPrefix(
        string manifestHash, string proportionsHash, string verbId,
        int intensityBp, int durationMilli, long seed)
    {
        var intensityBE = new byte[4]; BinaryPrimitives.WriteInt32BigEndian(intensityBE, intensityBp);
        var durationBE  = new byte[4]; BinaryPrimitives.WriteInt32BigEndian(durationBE,  durationMilli);
        var seedBE      = new byte[8]; BinaryPrimitives.WriteInt64BigEndian(seedBE,      seed);

        var list = new List<byte>(manifestHash.Length + proportionsHash.Length + verbId.Length + 19);
        list.AddRange(Encoding.ASCII.GetBytes(manifestHash));
        list.Add(0x00);
        list.AddRange(Encoding.ASCII.GetBytes(proportionsHash));
        list.Add(0x00);
        list.AddRange(Encoding.ASCII.GetBytes(verbId));
        list.Add(0x00);
        list.AddRange(intensityBE);
        list.AddRange(durationBE);
        list.AddRange(seedBE);
        return list.ToArray();
    }

    private static byte[] ChannelDigest(byte[] prefix, int step, int channelIdx)
    {
        var input = new byte[prefix.Length + 8];
        Buffer.BlockCopy(prefix, 0, input, 0, prefix.Length);
        BinaryPrimitives.WriteInt32BigEndian(input.AsSpan(prefix.Length, 4),     step);
        BinaryPrimitives.WriteInt32BigEndian(input.AsSpan(prefix.Length + 4, 4), channelIdx);
        return Blake2bHash.Hash(input, 32).Digest;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
