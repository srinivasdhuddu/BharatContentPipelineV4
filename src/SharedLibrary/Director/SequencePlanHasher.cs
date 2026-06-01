// BCOS-D1 — Deterministic SHA-256 over the canonical SequencePlan body.
// Mirrors ShotPlanHasher byte-for-byte in style (field-by-field StringBuilder,
// invariant-culture F3 doubles, lowercase 64-char hex output) and EMBEDS the
// existing ShotPlan hash so any change to per-shot content propagates upward.
//
// Excludes the JourneyHash field itself (it is what we compute) and excludes
// the wrapper JourneyId — same content under a different journey id is the
// SAME plan, only the wrapper differs. Same rule ShotPlanHasher uses for PlanId.
//
// Reason-trace namespace: VL.cog.dir.seq.hash

using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Director;

public static class SequencePlanHasher
{
    public static string Compute(
        ShotPlan shotPlan,
        IReadOnlyList<SequenceEntry> sequences,
        double totalDurationSec)
    {
        var sb = new StringBuilder(2048);
        sb.Append("v1\n");

        // Embed ShotPlan content via existing ShotPlanHasher so any inner-shot
        // change flips this hash too.
        var shotHash = ShotPlanHasher.Compute(
            shotPlan.ScriptId,
            shotPlan.TotalDurationSec,
            shotPlan.Shots);
        sb.Append("shotHash=").Append(shotHash).Append('\n');
        sb.Append("dur=").Append(F(totalDurationSec)).Append('\n');

        sb.Append("sequences=\n");
        foreach (var s in sequences)
        {
            sb.Append("  ").Append(s.Index)
              .Append('|').Append(s.SequenceId)
              .Append('|').Append(s.LocationId)
              .Append('|').Append(s.DisplayTitle)
              .Append('|').Append(s.ThemeKey)
              .Append('|').Append(string.Join(",", s.CulturalLanes.Lanes))
              .Append('|').Append(s.ShotIndexFromInclusive)
              .Append('|').Append(s.ShotIndexToExclusive)
              .Append('|').Append(F(s.TargetDurationSec))
              .Append('|').Append(NarratorBeatToken(s.NarratorBeat))
              .Append('|').Append((int)s.TransitionToNext)
              .Append('|').Append(s.Notes ?? "")
              .Append('\n');
        }

        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        var hash = SHA256.HashData(bytes);
        var hex = new StringBuilder(64);
        foreach (var b in hash) hex.Append(b.ToString("x2"));
        return hex.ToString();
    }

    private static string NarratorBeatToken(SequenceNarratorBeat? b)
    {
        if (b is null) return "-";
        // Field-by-field token, same separator family ('~') so '|' inside outer
        // line stays unambiguous. TargetLine is hashed as-is — caller is
        // responsible for canonicalisation upstream (D2 lands that primitive).
        var sb = new StringBuilder(128);
        sb.Append(b.LanguageTag)
          .Append('~').Append(b.CadenceKey)
          .Append('~').Append(b.TargetLine)
          .Append('~').Append(F(b.TargetDurationSec));
        return sb.ToString();
    }

    private static string F(double v) => v.ToString("F3", CultureInfo.InvariantCulture);
}
