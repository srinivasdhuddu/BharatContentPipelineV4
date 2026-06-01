// Bharat Cinema OS - Phase E3.4 - Camera grammar kernel.
//
// Deterministic camera path generator for a beat. Per-intent
// grammar:
//   StandWitness  -> locked elevated wide, static.
//   WalkToward    -> tracking dolly that pans with actor +Y.
//   FightStance   -> low-angle slow orbit around actor.
//
// Two different ENS / beat tensors -> two different paths (AIM
// roadmap claim #7).
//
// Reason-trace Ns = "rcos.pperf.camera".

namespace SharedLibrary.Intelligence.Pperf.V1;

using System;
using System.Collections.Generic;
using System.Globalization;
using SharedLibrary.Intelligence.Penv.V1;

public sealed record CameraKeyframe(
    int    Frame,
    double X, double Y, double Z,
    double EulerX, double EulerY, double EulerZ,
    double Lens);

public static class CameraGrammarKernel
{
    public const string Ns = "rcos.pperf.camera";

    public static IReadOnlyList<CameraKeyframe> Derive(
        BeatTensor beat, BattlefieldProportions env, int frameCount = 48)
    {
        if (frameCount < 2) throw new ArgumentOutOfRangeException(nameof(frameCount));
        var keys = new List<CameraKeyframe>(frameCount);

        double gr = env.GroundRadiusMeters;
        double hh = env.HorizonRingHeight;
        double i01 = Math.Clamp(beat.Intensity, 0.0, 1.0);
        const double fps = 24.0;

        switch (beat.Intent)
        {
            case BeatIntent.StandWitness:
            {
                // Locked elevated wide.
                double y = -gr * 1.4;
                double z = hh * 1.6;
                double rx = 1.2566; // ~72deg
                double lens = 35.0;
                for (int i = 0; i < frameCount; i++)
                    keys.Add(new CameraKeyframe(i, 0.0, y, z, rx, 0.0, 0.0, lens));
                break;
            }
            case BeatIntent.WalkToward:
            {
                // Tracking dolly, holds side framing while actor walks +Y.
                // Camera advances at same forward speed as actor (matched
                // via shared intensity) so actor stays mid-frame.
                double speed = 1.2 + i01 * 1.0;
                double y0 = -gr * 0.6;
                double z = 2.4;
                double rx = 1.45;
                double lens = 50.0;
                for (int i = 0; i < frameCount; i++)
                {
                    double t = i / fps;
                    double y = y0 + speed * t;
                    keys.Add(new CameraKeyframe(i, -4.0, y, z, rx, 0.0, 0.0, lens));
                }
                break;
            }
            case BeatIntent.FightStance:
            {
                // Slow low-angle orbit.
                double r = 6.0 + i01 * 2.0;
                double z = 1.2;
                double lens = 40.0;
                for (int i = 0; i < frameCount; i++)
                {
                    double t = i / fps;
                    double theta = beat.Phase * 2.0 * Math.PI + t * 0.4 * (1.0 + i01);
                    double x = r * Math.Sin(theta);
                    double y = -r * Math.Cos(theta);
                    // Yaw to face origin: rotation Z = theta + pi.
                    double rz = theta + Math.PI;
                    double rx = 1.40;
                    keys.Add(new CameraKeyframe(i, x, y, z, rx, 0.0, rz, lens));
                }
                break;
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(beat));
        }
        return keys;
    }

    public static string CanonicalJson(IReadOnlyList<CameraKeyframe> keys)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new System.Text.StringBuilder(keys.Count * 96);
        sb.Append("[");
        for (int i = 0; i < keys.Count; i++)
        {
            if (i > 0) sb.Append(",");
            var k = keys[i];
            sb.Append("{\"f\":").Append(k.Frame.ToString(inv))
              .Append(",\"x\":").Append(k.X.ToString("R", inv))
              .Append(",\"y\":").Append(k.Y.ToString("R", inv))
              .Append(",\"z\":").Append(k.Z.ToString("R", inv))
              .Append(",\"rx\":").Append(k.EulerX.ToString("R", inv))
              .Append(",\"ry\":").Append(k.EulerY.ToString("R", inv))
              .Append(",\"rz\":").Append(k.EulerZ.ToString("R", inv))
              .Append(",\"lens\":").Append(k.Lens.ToString("R", inv))
              .Append("}");
        }
        sb.Append("]");
        return sb.ToString();
    }
}
