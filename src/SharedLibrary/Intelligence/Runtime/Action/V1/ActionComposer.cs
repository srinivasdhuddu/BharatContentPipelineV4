// Phase A2 — ActionComposer.
//
// Compose(a, b, fadeFrames) → one signed Composed ActionClip.
// Innovation: integer cubic-Hermite (smoothstep) ease in [0..1000] for
// fade weight, so per-frame interpolation is byte-deterministic.
//
// Both inputs must share rig + fps. The result has FrameCount =
// a.FrameCount + b.FrameCount - fadeFrames (so the fade region is the
// last `fadeFrames` of a overlapping the first `fadeFrames` of b).
//
// Ns: cinema.rcos.runtime.action.compose

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Action.V1;

public static class ActionComposer
{
    public const string Ns = "cinema.rcos.runtime.action.compose";

    /// <summary>Cubic-Hermite (smoothstep) in integer thousandths: t in [0..1000] → [0..1000].</summary>
    private static int Smoothstep1000(int t)
    {
        if (t <= 0) return 0;
        if (t >= 1000) return 1000;
        // s = t*t*(3000-2t) / 1_000_000
        long s = (long)t * t * (3000 - 2 * (long)t);
        return (int)(s / 1_000_000L);
    }

    public static ActionClip Compose(
        string jobId, string clipId,
        ActionClip a, ActionClip b, int fadeFrames,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (a is null) throw new ArgumentNullException(nameof(a));
        if (b is null) throw new ArgumentNullException(nameof(b));
        if (!string.Equals(a.RigName, b.RigName, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason($"rig-mismatch:{a.RigName}!={b.RigName}"));
        if (a.FramesPerSecond != b.FramesPerSecond)
            throw new InvalidOperationException(Reason($"fps-mismatch:{a.FramesPerSecond}!={b.FramesPerSecond}"));
        if (fadeFrames < 0) throw new ArgumentOutOfRangeException(nameof(fadeFrames));
        if (fadeFrames > a.FrameCount || fadeFrames > b.FrameCount)
            throw new InvalidOperationException(Reason($"fade-too-long:{fadeFrames}|a={a.FrameCount}|b={b.FrameCount}"));

        int total = a.FrameCount + b.FrameCount - fadeFrames;
        var frames = ImmutableArray.CreateBuilder<ActionFrame>(total);

        // Frames 0..(a.FrameCount - fadeFrames - 1): pure a.
        int pureATail = a.FrameCount - fadeFrames;
        for (int i = 0; i < pureATail; i++)
            frames.Add(a.Frames[i] with { FrameIndex = i });

        // Fade region: blend a[pureATail+k] with b[k].
        for (int k = 0; k < fadeFrames; k++)
        {
            int outIdx = pureATail + k;
            int tThou = fadeFrames == 0 ? 1000 : ((k + 1) * 1000) / fadeFrames;
            int w = Smoothstep1000(tThou);
            var fa = a.Frames[pureATail + k];
            var fb = b.Frames[k];
            frames.Add(new ActionFrame(outIdx, BlendBoneFrames(fa.BoneFrames, fb.BoneFrames, w)));
        }

        // Frames pureATail+fadeFrames .. total-1: pure b (offset by fadeFrames).
        for (int j = fadeFrames; j < b.FrameCount; j++)
        {
            int outIdx = pureATail + j;
            frames.Add(b.Frames[j] with { FrameIndex = outIdx });
        }

        var seedBytes = Encoding.UTF8.GetBytes(
            $"{Ns}:{a.ClipHashBlake2b}|{b.ClipHashBlake2b}|fade={fadeFrames}");
        var seedHash = Convert.ToHexString(Blake2bHash.Hash(seedBytes, 32).Digest);

        var unsigned = new ActionClip(
            Schema: ActionClip.SchemaTag,
            JobId: jobId, ClipId: clipId, RigName: a.RigName,
            Kind: ActionKind.Composed,
            FramesPerSecond: a.FramesPerSecond,
            FrameCount: total,
            Frames: frames.MoveToImmutable(),
            SeedHashBlake2b: seedHash,
            ClipHashBlake2b: "", SignatureHex: "");
        return ActionClipSigner.Sign(unsigned, d, eExp, n);
    }

    private static ImmutableArray<BoneFrame> BlendBoneFrames(
        ImmutableArray<BoneFrame> a, ImmutableArray<BoneFrame> b, int wThou)
    {
        // Both arrays share bone order (same rig). Per-axis integer lerp:
        //   out = ( (1000-w)*a + w*b ) / 1000
        if (a.Length != b.Length)
            throw new InvalidOperationException($"{Ns}|bone-count-mismatch:{a.Length}!={b.Length}");
        var builder = ImmutableArray.CreateBuilder<BoneFrame>(a.Length);
        int wInv = 1000 - wThou;
        for (int i = 0; i < a.Length; i++)
        {
            if (!string.Equals(a[i].BoneName, b[i].BoneName, StringComparison.Ordinal))
                throw new InvalidOperationException($"{Ns}|bone-name-mismatch:{a[i].BoneName}!={b[i].BoneName}");
            builder.Add(new BoneFrame(
                a[i].BoneName,
                Lerp(a[i].TranslationXMm,    b[i].TranslationXMm,    wInv, wThou),
                Lerp(a[i].TranslationYMm,    b[i].TranslationYMm,    wInv, wThou),
                Lerp(a[i].TranslationZMm,    b[i].TranslationZMm,    wInv, wThou),
                Lerp(a[i].RotationXMilliDeg, b[i].RotationXMilliDeg, wInv, wThou),
                Lerp(a[i].RotationYMilliDeg, b[i].RotationYMilliDeg, wInv, wThou),
                Lerp(a[i].RotationZMilliDeg, b[i].RotationZMilliDeg, wInv, wThou)));
        }
        return builder.MoveToImmutable();
    }

    private static int Lerp(int av, int bv, int wInv, int w)
        => (int)(((long)av * wInv + (long)bv * w) / 1000L);

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
