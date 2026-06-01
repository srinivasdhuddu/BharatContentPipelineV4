// Phase A2 — Deterministic action primitives.
//
// Five primitives, all pure stateless static, all producing byte-equal
// ActionClips on re-emit from the same (jobId, seed, durationFrames).
//
// Innovation: int-thousandths sine via a 360-step LUT seeded by phase.
// No float anywhere in the signed bytes.
//
// Ns: cinema.rcos.runtime.action.primitive

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Action.V1;

public static class ActionPrimitives
{
    public const string Ns = "cinema.rcos.runtime.action.primitive";
    public const int DefaultFps = 24;

    /// <summary>360-entry integer sine LUT, value in thousandths (-1000..+1000).</summary>
    private static readonly int[] SinThousandthsLut = BuildSinLut();

    private static int[] BuildSinLut()
    {
        var arr = new int[360];
        for (int deg = 0; deg < 360; deg++)
            arr[deg] = (int)Math.Round(Math.Sin(deg * Math.PI / 180.0) * 1000.0);
        return arr;
    }

    private static int SinT(int phaseDeg)
    {
        var d = ((phaseDeg % 360) + 360) % 360;
        return SinThousandthsLut[d];
    }

    /// <summary>Cosine = sin(phase + 90).</summary>
    private static int CosT(int phaseDeg) => SinT(phaseDeg + 90);

    private static string SeedHash(string jobId, string kind, int fps, int frames)
    {
        var bytes = Encoding.UTF8.GetBytes($"{Ns}:{jobId}|{kind}|{fps}|{frames}");
        return Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
    }

    // Helper: build a BoneFrame for an unmoved bone.
    private static BoneFrame Rest(Bone b) =>
        new(b.Name, 0, 0, 0, 0, 0, 0);

    // -------------------------------------------------------------------
    // 1) IDLE — gentle chest breathing on Y axis + tiny head bob.
    // -------------------------------------------------------------------
    public static ActionClip Idle(
        string jobId, string clipId, Rig rig, int frameCount,
        BigInteger d, BigInteger eExp, BigInteger n, int fps = DefaultFps)
    {
        if (frameCount <= 0) throw new ArgumentOutOfRangeException(nameof(frameCount));
        var frames = ImmutableArray.CreateBuilder<ActionFrame>(frameCount);
        for (int i = 0; i < frameCount; i++)
        {
            int phase = (i * 360 * 30) / Math.Max(1, fps * 100); // ~0.3 Hz breathing
            int chestY = (SinT(phase) * 8) / 1000;                // +/- 8 mm
            int headBob = (SinT(phase + 30) * 4) / 1000;          // +/- 4 mm

            var bf = ImmutableArray.CreateBuilder<BoneFrame>(rig.Bones.Length);
            foreach (var b in rig.Bones)
            {
                bf.Add(b.Name switch
                {
                    "chest" => new BoneFrame(b.Name, 0, chestY, 0, 0, 0, 0),
                    "head"  => new BoneFrame(b.Name, 0, headBob, 0, 0, 0, 0),
                    _       => Rest(b),
                });
            }
            frames.Add(new ActionFrame(i, bf.MoveToImmutable()));
        }

        var unsigned = new ActionClip(
            Schema: ActionClip.SchemaTag,
            JobId: jobId, ClipId: clipId, RigName: rig.Name,
            Kind: ActionKind.Idle, FramesPerSecond: fps, FrameCount: frameCount,
            Frames: frames.MoveToImmutable(),
            SeedHashBlake2b: SeedHash(jobId, "Idle", fps, frameCount),
            ClipHashBlake2b: "", SignatureHex: "");
        return ActionClipSigner.Sign(unsigned, d, eExp, n);
    }

    // -------------------------------------------------------------------
    // 2) WALK — opposing hip + shoulder rotation, foot lift.
    // -------------------------------------------------------------------
    public static ActionClip Walk(
        string jobId, string clipId, Rig rig, int frameCount,
        BigInteger d, BigInteger eExp, BigInteger n, int fps = DefaultFps)
    {
        if (frameCount <= 0) throw new ArgumentOutOfRangeException(nameof(frameCount));
        const int cycleFrames = 24; // 1 second stride at 24 fps
        var frames = ImmutableArray.CreateBuilder<ActionFrame>(frameCount);
        for (int i = 0; i < frameCount; i++)
        {
            int phase = (i * 360) / cycleFrames;
            int hipL = (SinT(phase) * 22000) / 1000;          // +/- 22 deg in milli-deg
            int hipR = (SinT(phase + 180) * 22000) / 1000;
            int shoulderL = (SinT(phase + 180) * 18000) / 1000;
            int shoulderR = (SinT(phase) * 18000) / 1000;
            int pelvisY = (CosT(2 * phase) * 12) / 1000;       // bobbing

            var bf = ImmutableArray.CreateBuilder<BoneFrame>(rig.Bones.Length);
            foreach (var b in rig.Bones)
            {
                bf.Add(b.Name switch
                {
                    "pelvis"     => new BoneFrame(b.Name, 0, pelvisY, 0, 0, 0, 0),
                    "hip.l"      => new BoneFrame(b.Name, 0, 0, 0, hipL, 0, 0),
                    "hip.r"      => new BoneFrame(b.Name, 0, 0, 0, hipR, 0, 0),
                    "upperarm.l" => new BoneFrame(b.Name, 0, 0, 0, shoulderL, 0, 0),
                    "upperarm.r" => new BoneFrame(b.Name, 0, 0, 0, shoulderR, 0, 0),
                    _            => Rest(b),
                });
            }
            frames.Add(new ActionFrame(i, bf.MoveToImmutable()));
        }

        var unsigned = new ActionClip(
            Schema: ActionClip.SchemaTag,
            JobId: jobId, ClipId: clipId, RigName: rig.Name,
            Kind: ActionKind.Walk, FramesPerSecond: fps, FrameCount: frameCount,
            Frames: frames.MoveToImmutable(),
            SeedHashBlake2b: SeedHash(jobId, "Walk", fps, frameCount),
            ClipHashBlake2b: "", SignatureHex: "");
        return ActionClipSigner.Sign(unsigned, d, eExp, n);
    }

    // -------------------------------------------------------------------
    // 3) GESTURE WAVE — right hand raised + lateral oscillation.
    // -------------------------------------------------------------------
    public static ActionClip GestureWave(
        string jobId, string clipId, Rig rig, int frameCount,
        BigInteger d, BigInteger eExp, BigInteger n, int fps = DefaultFps)
    {
        if (frameCount <= 0) throw new ArgumentOutOfRangeException(nameof(frameCount));
        var frames = ImmutableArray.CreateBuilder<ActionFrame>(frameCount);
        for (int i = 0; i < frameCount; i++)
        {
            int liftPhase = Math.Min(360, (i * 360) / Math.Max(1, fps));
            int liftDeg = (SinT(Math.Min(90, liftPhase / 2)) * 110000) / 1000;
            int waveDeg = (SinT((i * 360) / 12) * 25000) / 1000;
            var bf = ImmutableArray.CreateBuilder<BoneFrame>(rig.Bones.Length);
            foreach (var b in rig.Bones)
            {
                bf.Add(b.Name switch
                {
                    "upperarm.r" => new BoneFrame(b.Name, 0, 0, 0, 0, 0, liftDeg),
                    "forearm.r"  => new BoneFrame(b.Name, 0, 0, 0, 0, 0, waveDeg),
                    _            => Rest(b),
                });
            }
            frames.Add(new ActionFrame(i, bf.MoveToImmutable()));
        }

        var unsigned = new ActionClip(
            Schema: ActionClip.SchemaTag,
            JobId: jobId, ClipId: clipId, RigName: rig.Name,
            Kind: ActionKind.GestureWave, FramesPerSecond: fps, FrameCount: frameCount,
            Frames: frames.MoveToImmutable(),
            SeedHashBlake2b: SeedHash(jobId, "GestureWave", fps, frameCount),
            ClipHashBlake2b: "", SignatureHex: "");
        return ActionClipSigner.Sign(unsigned, d, eExp, n);
    }

    // -------------------------------------------------------------------
    // 4) GESTURE POINT — right arm forward, finger pointing direction.
    // -------------------------------------------------------------------
    public static ActionClip GesturePoint(
        string jobId, string clipId, Rig rig, int frameCount,
        BigInteger d, BigInteger eExp, BigInteger n, int fps = DefaultFps)
    {
        if (frameCount <= 0) throw new ArgumentOutOfRangeException(nameof(frameCount));
        var frames = ImmutableArray.CreateBuilder<ActionFrame>(frameCount);
        for (int i = 0; i < frameCount; i++)
        {
            int easeDeg = Math.Min(90000, (i * 90000) / Math.Max(1, fps / 2));
            var bf = ImmutableArray.CreateBuilder<BoneFrame>(rig.Bones.Length);
            foreach (var b in rig.Bones)
            {
                bf.Add(b.Name switch
                {
                    "upperarm.r" => new BoneFrame(b.Name, 0, 0, 0, easeDeg, 0, 0),
                    "forearm.r"  => new BoneFrame(b.Name, 0, 0, 0, 0, 0, 0),
                    "hand.r"     => new BoneFrame(b.Name, 0, 0, 0, 0, 0, 0),
                    _            => Rest(b),
                });
            }
            frames.Add(new ActionFrame(i, bf.MoveToImmutable()));
        }

        var unsigned = new ActionClip(
            Schema: ActionClip.SchemaTag,
            JobId: jobId, ClipId: clipId, RigName: rig.Name,
            Kind: ActionKind.GesturePoint, FramesPerSecond: fps, FrameCount: frameCount,
            Frames: frames.MoveToImmutable(),
            SeedHashBlake2b: SeedHash(jobId, "GesturePoint", fps, frameCount),
            ClipHashBlake2b: "", SignatureHex: "");
        return ActionClipSigner.Sign(unsigned, d, eExp, n);
    }

    // -------------------------------------------------------------------
    // 5) LIPSYNC — jaw drop driven by a per-frame amplitude curve.
    // The curve is supplied as int thousandths in [0..1000] — meant to
    // be the envelope of a TTS waveform sampled at fps (Phase A3 will
    // produce it). For Phase A2 we self-seed a sinusoidal envelope so
    // the primitive is testable in isolation.
    // -------------------------------------------------------------------
    public static ActionClip LipSync(
        string jobId, string clipId, Rig rig,
        ImmutableArray<int> envelopeThousandths,
        BigInteger d, BigInteger eExp, BigInteger n, int fps = DefaultFps)
    {
        if (envelopeThousandths.IsDefault || envelopeThousandths.Length == 0)
            throw new ArgumentException($"{Ns}:envelope-empty", nameof(envelopeThousandths));
        int frameCount = envelopeThousandths.Length;
        var frames = ImmutableArray.CreateBuilder<ActionFrame>(frameCount);
        for (int i = 0; i < frameCount; i++)
        {
            // Clamp envelope to [0..1000] then map to 0..-22000 milli-deg jaw drop.
            int amp = Math.Clamp(envelopeThousandths[i], 0, 1000);
            int jawDrop = -((amp * 22000) / 1000);
            var bf = ImmutableArray.CreateBuilder<BoneFrame>(rig.Bones.Length);
            foreach (var b in rig.Bones)
            {
                bf.Add(b.Name == "jaw"
                    ? new BoneFrame(b.Name, 0, 0, 0, jawDrop, 0, 0)
                    : Rest(b));
            }
            frames.Add(new ActionFrame(i, bf.MoveToImmutable()));
        }

        var unsigned = new ActionClip(
            Schema: ActionClip.SchemaTag,
            JobId: jobId, ClipId: clipId, RigName: rig.Name,
            Kind: ActionKind.LipSync, FramesPerSecond: fps, FrameCount: frameCount,
            Frames: frames.MoveToImmutable(),
            SeedHashBlake2b: SeedHash(jobId, $"LipSync:{frameCount}", fps, frameCount),
            ClipHashBlake2b: "", SignatureHex: "");
        return ActionClipSigner.Sign(unsigned, d, eExp, n);
    }

    /// <summary>
    /// Convenience: build a sinusoidal envelope so LipSync can be tested
    /// in isolation before Phase A3 ships real TTS envelopes.
    /// </summary>
    public static ImmutableArray<int> SyntheticEnvelope(int frameCount, int beatsPerSecond, int fps = DefaultFps)
    {
        if (frameCount <= 0) throw new ArgumentOutOfRangeException(nameof(frameCount));
        if (beatsPerSecond <= 0) throw new ArgumentOutOfRangeException(nameof(beatsPerSecond));
        var b = ImmutableArray.CreateBuilder<int>(frameCount);
        for (int i = 0; i < frameCount; i++)
        {
            int phase = (i * 360 * beatsPerSecond) / Math.Max(1, fps);
            int s = SinT(phase);
            int amp = ((s + 1000) * 500) / 2000; // -1000..+1000 -> 0..500
            b.Add(amp);
        }
        return b.MoveToImmutable();
    }
}
