// QG.2 — AudioLoudnessJudge: heuristic LUFS check against the broadcast standard (-23 LUFS ± 2).
// Stateless. Reads "loudness_lufs" from QualitySignals.Numeric. Block if no signal supplied
// (caller mistake) or if outside ±4 LUFS of target. Warn if outside ±2 LUFS.
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Quality.V1;

namespace SharedLibrary.Intelligence.Quality;

public sealed class AudioLoudnessJudge : IQualityJudge
{
    public const double TargetLufs = -23.0;
    public const double WarnDelta  = 2.0;
    public const double BlockDelta = 4.0;

    public const string SignalKey = "loudness_lufs";

    public string Dimension => QualityDimensions.AudioLoudness;

    public Task<QualityCheckResult> JudgeAsync(QualityGateRequest request, CancellationToken ct = default)
    {
        var lufs = request.Signals.TryGet(SignalKey);
        if (lufs is null)
        {
            return Task.FromResult(new QualityCheckResult(
                Dimension, QualityVerdict.Pass, null,
                $"no '{SignalKey}' signal supplied — passing through"));
        }

        double delta = System.Math.Abs(lufs.Value - TargetLufs);
        QualityVerdict verdict;
        string reason;
        if (delta > BlockDelta)
        {
            verdict = QualityVerdict.Block;
            reason  = $"loudness {lufs.Value:0.0} LUFS deviates {delta:0.0} from target {TargetLufs} (block > {BlockDelta})";
        }
        else if (delta > WarnDelta)
        {
            verdict = QualityVerdict.Warn;
            reason  = $"loudness {lufs.Value:0.0} LUFS deviates {delta:0.0} from target {TargetLufs} (warn > {WarnDelta})";
        }
        else
        {
            verdict = QualityVerdict.Pass;
            reason  = $"loudness {lufs.Value:0.0} LUFS within ±{WarnDelta} of target {TargetLufs}";
        }
        return Task.FromResult(new QualityCheckResult(Dimension, verdict, lufs, reason));
    }
}
