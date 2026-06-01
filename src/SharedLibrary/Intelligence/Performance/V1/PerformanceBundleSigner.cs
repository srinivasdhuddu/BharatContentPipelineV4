// Bharat Cinema OS · Tier 6.1 · Stream03 PerformanceBundle signers.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.CharacterKit.V1;
using SharedLibrary.Intelligence.Lipsync.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Performance.V1;

public static class BodyPoseTrackSigner
{
    public const string Ns = "cinema.performance.pose.track";

    public static BodyPoseTrack Mint(
        string identityHashHex,
        long beatIndex,
        IReadOnlyList<BodyPoseKeyframe> keyframes,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ValidateIdentity(identityHashHex);
        if (beatIndex < 0) throw new InvalidOperationException(Reason($"beat-negative|{beatIndex}"));
        if (keyframes is null || keyframes.Count < BodyPoseTrack.MinKeyframeCount)
            throw new InvalidOperationException(Reason($"keyframe-count|{keyframes?.Count ?? 0}"));

        // Sort canonically: (TimeMs, ChannelOrdinal).
        var sorted = keyframes
            .OrderBy(k => k.TimeMs)
            .ThenBy(k => k.ChannelOrdinal)
            .ToList();

        long prevTime = -1; int prevOrd = -1;
        foreach (var k in sorted)
        {
            if (!Enum.IsDefined(typeof(BodyPoseChannel), k.Channel))
                throw new InvalidOperationException(Reason($"channel-undef|{k.Channel}"));
            if (k.ChannelOrdinal != (int)k.Channel)
                throw new InvalidOperationException(Reason($"channel-ordinal-mismatch|{k.Channel}|{k.ChannelOrdinal}"));
            if (k.TimeMs < BodyPoseKeyframe.TimeMin || k.TimeMs > BodyPoseKeyframe.TimeMax)
                throw new InvalidOperationException(Reason($"time-oor|{k.TimeMs}"));
            if (double.IsNaN(k.Value) || double.IsInfinity(k.Value))
                throw new InvalidOperationException(Reason($"value-not-finite|{k.Value}"));
            if (k.Value < BodyPoseKeyframe.ValueMin || k.Value > BodyPoseKeyframe.ValueMax)
                throw new InvalidOperationException(Reason($"value-oor|{k.Value}"));
            // Reject duplicate (time, channel) pairs.
            if (k.TimeMs == prevTime && k.ChannelOrdinal == prevOrd)
                throw new InvalidOperationException(Reason($"duplicate-key|{k.TimeMs}|{k.ChannelOrdinal}"));
            prevTime = k.TimeMs; prevOrd = k.ChannelOrdinal;
        }

        var totalMs = sorted[^1].TimeMs;
        var draft = new BodyPoseTrack(
            Schema:                   BodyPoseTrack.SchemaTag,
            CharacterIdentityHashHex: identityHashHex,
            BeatIndex:                beatIndex,
            Keyframes:                sorted,
            TotalDurationMs:          totalMs,
            TrackHashBlake2bHex:      "",
            SignatureHex:             "");
        var bytes = Canonical(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            TrackHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(BodyPoseTrack t, BigInteger eExp, BigInteger n)
    {
        if (t is null) return false;
        if (t.Schema != BodyPoseTrack.SchemaTag) return false;
        try { ValidateIdentity(t.CharacterIdentityHashHex); } catch { return false; }
        if (t.BeatIndex < 0) return false;
        if (t.Keyframes is null || t.Keyframes.Count < BodyPoseTrack.MinKeyframeCount) return false;
        // Verify canonical sort & validity.
        long prevTime = -1; int prevOrd = -1;
        foreach (var k in t.Keyframes)
        {
            if (!Enum.IsDefined(typeof(BodyPoseChannel), k.Channel)) return false;
            if (k.ChannelOrdinal != (int)k.Channel) return false;
            if (k.Value < BodyPoseKeyframe.ValueMin || k.Value > BodyPoseKeyframe.ValueMax) return false;
            if (k.TimeMs < prevTime) return false;
            if (k.TimeMs == prevTime && k.ChannelOrdinal <= prevOrd) return false;
            prevTime = k.TimeMs; prevOrd = k.ChannelOrdinal;
        }
        if (t.TotalDurationMs != t.Keyframes[^1].TimeMs) return false;
        var draft = t with { TrackHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), t.TrackHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(t.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static void ValidateIdentity(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex) || hex.Length != BodyPoseTrack.HashHexBytes)
            throw new InvalidOperationException(Reason($"identity-hash-bad-length|{hex?.Length ?? 0}"));
        foreach (var c in hex)
            if (!((c >= '0' && c <= '9') || (c >= 'A' && c <= 'F')))
                throw new InvalidOperationException(Reason("identity-hash-not-upper-hex"));
    }

    private static byte[] Canonical(BodyPoseTrack t)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", t.Schema);
            w.WriteString("id",     t.CharacterIdentityHashHex);
            w.WriteNumber("beat",   t.BeatIndex);
            w.WriteStartArray("kf");
            foreach (var k in t.Keyframes)
            {
                w.WriteStartArray();
                w.WriteNumberValue(k.TimeMs);
                w.WriteNumberValue(k.ChannelOrdinal);
                w.WriteNumberValue(k.Value);
                w.WriteEndArray();
            }
            w.WriteEndArray();
            w.WriteNumber("total",  t.TotalDurationMs);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class PerformanceBundleSigner
{
    public const string Ns = "cinema.performance.bundle";

    public static PerformanceBundle Assemble(
        string beatId,
        CharacterKit.V1.CharacterKit kit,
        MultilingualLipsyncSchedule lipsync,
        BodyPoseTrack poseTrack,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(beatId)) throw new InvalidOperationException(Reason("beat-id-blank"));
        if (kit is null) throw new InvalidOperationException(Reason("kit-null"));
        if (lipsync is null) throw new InvalidOperationException(Reason("lipsync-null"));
        if (poseTrack is null) throw new InvalidOperationException(Reason("pose-null"));
        if (!CharacterKitSigner.Verify(kit, eExp, n))      throw new InvalidOperationException(Reason("kit-unverified"));
        if (!MultilingualLipsyncScheduleSigner.Verify(lipsync, eExp, n)) throw new InvalidOperationException(Reason("lipsync-unverified"));
        if (!BodyPoseTrackSigner.Verify(poseTrack, eExp, n)) throw new InvalidOperationException(Reason("pose-unverified"));
        if (!string.Equals(poseTrack.CharacterIdentityHashHex, kit.IdentityHashBlake2bHex, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("pose-identity-mismatch"));
        if (poseTrack.BeatIndex != lipsync.BeatIndex)
            throw new InvalidOperationException(Reason($"beat-index-mismatch|pose={poseTrack.BeatIndex}|lipsync={lipsync.BeatIndex}"));

        long total = Math.Max(lipsync.TotalDurationMs, poseTrack.TotalDurationMs);
        if (Math.Abs(lipsync.TotalDurationMs - poseTrack.TotalDurationMs) > PerformanceBundle.DurationToleranceMs)
            throw new InvalidOperationException(Reason($"duration-drift|lipsync={lipsync.TotalDurationMs}|pose={poseTrack.TotalDurationMs}"));

        var reasons = new List<string>
        {
            $"{Ns}/kit-identity={kit.IdentityHashBlake2bHex}",
            $"{Ns}/lipsync-content={lipsync.ContentIdBlake2bHex}|events={lipsync.Events.Count}",
            $"{Ns}/pose-hash={poseTrack.TrackHashBlake2bHex}|keys={poseTrack.Keyframes.Count}|total={total}ms",
        };
        var draft = new PerformanceBundle(
            Schema:                       PerformanceBundle.SchemaTag,
            BeatId:                       beatId,
            BeatIndex:                    lipsync.BeatIndex,
            CharacterIdentityHashHex:     kit.IdentityHashBlake2bHex,
            KitHashHex:                   kit.KitHashBlake2bHex,
            LipsyncScheduleContentIdHex:  lipsync.ContentIdBlake2bHex,
            PoseTrackHashHex:             poseTrack.TrackHashBlake2bHex,
            TotalDurationMs:              total,
            ReasonTrace:                  reasons,
            BundleHashBlake2bHex:         "",
            SignatureHex:                 "");
        var bytes = Canonical(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            BundleHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PerformanceBundle b, BigInteger eExp, BigInteger n)
    {
        if (b is null) return false;
        if (b.Schema != PerformanceBundle.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(b.BeatId)) return false;
        if (b.BeatIndex < 0) return false;
        if (b.ReasonTrace is null || b.ReasonTrace.Count < PerformanceBundle.MinReasonTraceCount) return false;
        if (b.CharacterIdentityHashHex.Length != PerformanceBundle.HashHexBytes) return false;
        var draft = b with { BundleHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), b.BundleHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(b.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(PerformanceBundle b)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",  b.Schema);
            w.WriteString("beat",    b.BeatId);
            w.WriteNumber("beatIdx", b.BeatIndex);
            w.WriteString("id",      b.CharacterIdentityHashHex);
            w.WriteString("kit",     b.KitHashHex);
            w.WriteString("ls",      b.LipsyncScheduleContentIdHex);
            w.WriteString("pose",    b.PoseTrackHashHex);
            w.WriteNumber("total",   b.TotalDurationMs);
            w.WriteStartArray("reasons");
            foreach (var r in b.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
