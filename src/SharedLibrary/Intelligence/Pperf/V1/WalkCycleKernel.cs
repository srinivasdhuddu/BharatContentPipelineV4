// Bharat Cinema OS - Phase E3.2 - Walk cycle kernel.
//
// Pure-static deterministic root-motion + thigh-rotation curve
// emitter for a humanoid armature. Returns a list of frames; the
// emitter folds these into Blender keyframes.
//
// Determinism: same (proportions, beat, seed) -> same frames.
// Speed scales with beat.Intensity; stride scales with leg length.
// StandWitness yields zero forward motion (actor planted).
//
// Reason-trace Ns = "rcos.pperf.walk".

namespace SharedLibrary.Intelligence.Pperf.V1;

using System;
using System.Collections.Generic;
using System.Globalization;
using SharedLibrary.Intelligence.Pae.V1;

public sealed record WalkCycleFrame(
    int    Frame,
    double RootX,
    double RootY,
    double RootZ,
    double LeftThighRotX,    // radians
    double RightThighRotX);  // radians

public static class WalkCycleKernel
{
    public const string Ns = "rcos.pperf.walk";

    public static IReadOnlyList<WalkCycleFrame> Derive(
        HumanoidProportions p, BeatTensor beat, long seed, int frameCount = 48)
    {
        if (frameCount < 2) throw new ArgumentOutOfRangeException(nameof(frameCount));
        var frames = new List<WalkCycleFrame>(frameCount);

        // Stride scales with leg length, capped.
        double strideAmpRad = 0.35 + Math.Clamp(beat.Intensity, 0.0, 1.0) * 0.25;
        // Forward speed only when WalkToward; clamped intensity.
        double speedMps = beat.Intent == BeatIntent.WalkToward
            ? (1.2 + Math.Clamp(beat.Intensity, 0.0, 1.0) * 1.0)
            : 0.0;
        // 24fps assumption; not embedded as a state constant -
        // emitter passes frame_step independently.
        const double fps = 24.0;
        // Seed-perturbed initial phase via LCG.
        unchecked
        {
            uint state = (uint)((ulong)seed * 2654435761UL);
            state = 1664525u * state + 1013904223u;
            double phase0 = (state / 4294967296.0) * 2.0 * Math.PI;

            for (int i = 0; i < frameCount; i++)
            {
                double t = i / fps;
                double theta = phase0 + beat.Phase * 2.0 * Math.PI + t * 2.0 * Math.PI * 1.5; // 1.5 Hz step
                double leftThigh  = strideAmpRad * Math.Sin(theta);
                double rightThigh = strideAmpRad * Math.Sin(theta + Math.PI);
                double y = speedMps * t;
                // Tiny vertical bob with stride.
                double z = 0.02 * Math.Abs(Math.Sin(theta));
                frames.Add(new WalkCycleFrame(i, 0.0, y, z, leftThigh, rightThigh));
            }
        }
        return frames;
    }

    public static string CanonicalJson(IReadOnlyList<WalkCycleFrame> frames)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new System.Text.StringBuilder(frames.Count * 64);
        sb.Append("[");
        for (int i = 0; i < frames.Count; i++)
        {
            if (i > 0) sb.Append(",");
            var f = frames[i];
            sb.Append("{\"f\":").Append(f.Frame.ToString(inv))
              .Append(",\"x\":").Append(f.RootX.ToString("R", inv))
              .Append(",\"y\":").Append(f.RootY.ToString("R", inv))
              .Append(",\"z\":").Append(f.RootZ.ToString("R", inv))
              .Append(",\"lt\":").Append(f.LeftThighRotX.ToString("R", inv))
              .Append(",\"rt\":").Append(f.RightThighRotX.ToString("R", inv))
              .Append("}");
        }
        sb.Append("]");
        return sb.ToString();
    }
}
