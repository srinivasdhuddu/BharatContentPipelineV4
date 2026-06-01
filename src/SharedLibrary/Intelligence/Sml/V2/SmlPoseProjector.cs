// Bharat Cinema OS · Tier 6.5 · E42 SML→Pose projector (V2 additive).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Performance.V1;
using SharedLibrary.Intelligence.Sml.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Sml.V2;

/// <summary>
/// Projects an SmlMotionReceipt onto a deterministic per-BodyPoseChannel
/// bias schedule. Closed-form, no LLM. Hero/Villain/Neutral archetypes
/// each define a per-channel base bias vector; the projector folds
/// rhythm-continuity and interruption-frequency into a master gain, then
/// scales by ProjectionIntensity.
///
/// Output is bound back to the source motion-hash so a tampered SML
/// receipt cannot share a projection.
/// </summary>
public static class SmlPoseProjector
{
    public const string Ns = "cinema.sml.pose.projection";

    // Per-channel base biases keyed by ArchetypeKind. Indexed by channel
    // ordinal-1 (so [0]=SpineTilt..[11]=JawOpen). Values are pre-gain.
    private static readonly Dictionary<ArchetypeKind, double[]> BaseBiasByArchetype = new()
    {
        // Neutral: rest pose, all zeros.
        [ArchetypeKind.Neutral] = new double[12],
        // Hero: tall spine, open extension, level gaze, controlled jaw.
        [ArchetypeKind.Hero] = new[]
        {
            +0.30,  // SpineTilt           (forward stance)
            +0.10,  // SpineRotation       (slight twist)
             0.00,  // HipsTranslation
            +0.50,  // LeftArmExtension
            +0.50,  // RightArmExtension
            +0.30,  // LeftHandMudra
            +0.30,  // RightHandMudra
            +0.10,  // HeadTilt            (up)
             0.00,  // HeadRotation
             0.00,  // EyeGazeYaw          (level)
            +0.05,  // EyeGazePitch        (slight up)
             0.00,  // JawOpen
        },
        // Villain: hunched spine, asymmetric arms, gaze down, clenched jaw.
        [ArchetypeKind.Villain] = new[]
        {
            -0.30,  // SpineTilt           (hunched)
            -0.20,  // SpineRotation       (turned away)
             0.00,  // HipsTranslation
            +0.60,  // LeftArmExtension    (asymmetric reach)
            -0.40,  // RightArmExtension   (withdrawn)
            -0.40,  // LeftHandMudra       (claw)
            -0.40,  // RightHandMudra
            -0.20,  // HeadTilt            (down)
            +0.30,  // HeadRotation        (askance)
            +0.20,  // EyeGazeYaw          (sidelong)
            -0.30,  // EyeGazePitch        (down)
            -0.20,  // JawOpen             (clenched)
        },
    };

    public static SmlPoseProjection Project(
        SmlMotionReceipt motion,
        double           projectionIntensity,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (motion is null) throw new InvalidOperationException(Reason("motion-null"));
        if (string.IsNullOrWhiteSpace(motion.ShotId))       throw new InvalidOperationException(Reason("shot-id-blank"));
        if (string.IsNullOrWhiteSpace(motion.EmbodimentId)) throw new InvalidOperationException(Reason("embodiment-id-blank"));
        if (string.IsNullOrWhiteSpace(motion.MotionHashBlake2b) || motion.MotionHashBlake2b.Length != SmlPoseProjection.HashHexBytes)
            throw new InvalidOperationException(Reason("motion-hash-malformed"));
        if (double.IsNaN(projectionIntensity) || double.IsInfinity(projectionIntensity) ||
            projectionIntensity < 0.0 || projectionIntensity > 1.0)
            throw new InvalidOperationException(Reason($"intensity-oor|{projectionIntensity}"));
        if (!SmlMotionSigner.Verify(motion, eExp, n))
            throw new InvalidOperationException(Reason("motion-unverified"));
        if (!BaseBiasByArchetype.TryGetValue(motion.Archetype, out var baseVec))
            throw new InvalidOperationException(Reason($"archetype-undef|{motion.Archetype}"));

        // Master gain: rhythm-continuity boosts (smoother → bigger expression);
        // interruption-frequency suppresses (jagged → contained). Both are
        // taken from V1 receipt and assumed [0,1] by V1's signer.
        double rhythm    = Clamp01(motion.RhythmContinuity);
        double interrupt = Clamp01(motion.InterruptionFrequency);
        double gain      = projectionIntensity * (0.5 + 0.5 * rhythm) * (1.0 - 0.5 * interrupt);
        gain             = Clamp01(gain);

        // Build per-channel bias schedule, canonical-sorted by ordinal.
        var biases = new List<SmlPoseChannelBias>(SmlPoseProjection.ChannelCount);
        foreach (BodyPoseChannel ch in Enum.GetValues<BodyPoseChannel>().OrderBy(v => (int)v))
        {
            int ord    = (int)ch;
            double raw = baseVec[ord - 1] * gain;
            double v   = Math.Clamp(raw, SmlPoseChannelBias.BiasMin, SmlPoseChannelBias.BiasMax);
            biases.Add(new SmlPoseChannelBias(ord, ch.ToString(), v));
        }

        var reasons = new List<string>
        {
            $"{Ns}/shot={motion.ShotId}|embodiment={motion.EmbodimentId}|archetype={motion.Archetype}",
            $"{Ns}/rhythm={rhythm:F3}|interrupt={interrupt:F3}|intensity={projectionIntensity:F3}|gain={gain:F3}",
            $"{Ns}/source-motion={motion.MotionHashBlake2b}",
        };

        var draft = new SmlPoseProjection(
            Schema:                   SmlPoseProjection.SchemaTag,
            ShotId:                   motion.ShotId,
            EmbodimentId:             motion.EmbodimentId,
            ArchetypeOrdinal:         (int)motion.Archetype,
            ProjectionIntensity:      projectionIntensity,
            SourceMotionHashHex:      motion.MotionHashBlake2b,
            ChannelBiases:            biases,
            ReasonTrace:              reasons,
            ProjectionHashBlake2bHex: "",
            SignatureHex:             "");

        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ProjectionHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex             = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(SmlPoseProjection p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != SmlPoseProjection.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(p.ShotId)) return false;
        if (string.IsNullOrWhiteSpace(p.EmbodimentId)) return false;
        if (p.SourceMotionHashHex?.Length != SmlPoseProjection.HashHexBytes) return false;
        if (p.ProjectionHashBlake2bHex?.Length != SmlPoseProjection.HashHexBytes) return false;
        if (p.ReasonTrace is null || p.ReasonTrace.Count < SmlPoseProjection.MinReasonTraceCount) return false;
        if (p.ChannelBiases is null || p.ChannelBiases.Count != SmlPoseProjection.ChannelCount) return false;
        if (p.ProjectionIntensity < 0.0 || p.ProjectionIntensity > 1.0) return false;
        // Canonical-ordinal sort 1..12, no duplicates, valid enum.
        for (int i = 0; i < p.ChannelBiases.Count; i++)
        {
            var b = p.ChannelBiases[i];
            if (b.ChannelOrdinal != i + 1) return false;
            if (!Enum.IsDefined(typeof(BodyPoseChannel), b.ChannelOrdinal)) return false;
            if (double.IsNaN(b.Bias) || double.IsInfinity(b.Bias)) return false;
            if (b.Bias < SmlPoseChannelBias.BiasMin || b.Bias > SmlPoseChannelBias.BiasMax) return false;
            var expectedName = ((BodyPoseChannel)b.ChannelOrdinal).ToString();
            if (!string.Equals(b.ChannelName, expectedName, StringComparison.Ordinal)) return false;
        }
        if (!Enum.IsDefined(typeof(ArchetypeKind), p.ArchetypeOrdinal)) return false;

        var draft = p with { ProjectionHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.ProjectionHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static double Clamp01(double v) => Math.Clamp(v, 0.0, 1.0);

    private static byte[] Canonical(SmlPoseProjection p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",      p.Schema);
            w.WriteString("shot",        p.ShotId);
            w.WriteString("embodiment",  p.EmbodimentId);
            w.WriteNumber("archetype",   p.ArchetypeOrdinal);
            w.WriteNumber("intensity",   p.ProjectionIntensity);
            w.WriteString("source",      p.SourceMotionHashHex);
            w.WriteStartArray("biases");
            foreach (var b in p.ChannelBiases)
            {
                w.WriteStartObject();
                w.WriteNumber("ord",  b.ChannelOrdinal);
                w.WriteString("name", b.ChannelName);
                w.WriteNumber("bias", b.Bias);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("reasons");
            foreach (var r in p.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
