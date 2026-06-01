// Cinema OS Phase X — A.8 KAN-14
// Deterministic SHA-256 over the canonical ShotPlan body. Excludes the
// CognitiveBundleHash and PlanId fields themselves so the hash describes
// exclusively the visual/cinematic content, not the wrapper.
//
// Determinism rules:
//   1. Doubles formatted with InvariantCulture, "F3" (3 decimals).
//   2. Field order fixed by this writer — JSON property order is irrelevant
//      because we serialise field-by-field.
//   3. Lists serialised in their input order (caller must already have
//      stable order — Director emits shots ordered by Index).
//   4. SHA-256 hex, lowercase, 64 chars.

using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Director;

public static class ShotPlanHasher
{
    public static string Compute(string scriptId, double totalDurationSec, IReadOnlyList<ShotEntry> shots)
    {
        var sb = new StringBuilder(2048);
        sb.Append("v1\n");
        sb.Append("scriptId=").Append(scriptId).Append('\n');
        sb.Append("dur=").Append(F(totalDurationSec)).Append('\n');
        sb.Append("shots=\n");
        foreach (var s in shots)
        {
            sb.Append("  ").Append(s.Index)
              .Append('|').Append(s.BeatId)
              .Append('|').Append(s.SceneId)
              .Append('|').Append((int)s.Engine)
              .Append('|').Append((int)s.Shot)
              .Append('|').Append((int)s.Lens)
              .Append('|').Append((int)s.Camera)
              .Append('|').Append(s.Lighting)
              .Append('|').Append(F(s.DurationSec))
              .Append('|').Append(s.VoiceSpeaker ?? "")
              .Append('|').Append(s.LipSync ? "1" : "0")
              .Append('|').Append(s.Emotion)
              .Append('|').Append((int)s.BgmMood)
              .Append('|').Append((int)s.CutToNext)
              .Append('|').Append(s.EnvironmentId ?? "")
              .Append('|').Append(string.Join(",", s.Characters))
              .Append('|').Append(s.Dialogue ?? "")
              .Append('\n');
        }
        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        var hash = SHA256.HashData(bytes);
        var hex = new StringBuilder(64);
        foreach (var b in hash) hex.Append(b.ToString("x2"));
        return hex.ToString();
    }

    private static string F(double v) => v.ToString("F3", CultureInfo.InvariantCulture);
}
