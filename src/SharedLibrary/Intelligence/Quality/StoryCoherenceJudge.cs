// QG.2 — StoryCoherenceJudge: heuristic threshold check on a "story_coherence_score" (0..1)
// signal. Cold-start passes-through when no signal supplied. Production swap: AzureOpenAI
// chat completion that scores scene-to-scene narrative consistency, fed into Signals by the
// Orchestrator before EvaluateAsync.
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Quality.V1;

namespace SharedLibrary.Intelligence.Quality;

public sealed class StoryCoherenceJudge : IQualityJudge
{
    public const double DefaultBlockThreshold = 0.40;
    public const double DefaultWarnThreshold  = 0.65;
    public const string SignalKey = "story_coherence_score";

    private readonly double _blockThreshold;
    private readonly double _warnThreshold;

    public StoryCoherenceJudge(
        double blockThreshold = DefaultBlockThreshold,
        double warnThreshold  = DefaultWarnThreshold)
    {
        _blockThreshold = blockThreshold;
        _warnThreshold  = warnThreshold;
    }

    public string Dimension => QualityDimensions.StoryCoherence;

    public Task<QualityCheckResult> JudgeAsync(QualityGateRequest request, CancellationToken ct = default)
    {
        var score = request.Signals.TryGet(SignalKey);
        if (score is null)
        {
            return Task.FromResult(new QualityCheckResult(
                Dimension, QualityVerdict.Pass, null,
                $"no '{SignalKey}' signal supplied — passing through (cold-start)"));
        }

        QualityVerdict verdict;
        string reason;
        if (score < _blockThreshold)
        {
            verdict = QualityVerdict.Block;
            reason  = $"coherence {score:P0} below block threshold {_blockThreshold:P0}";
        }
        else if (score < _warnThreshold)
        {
            verdict = QualityVerdict.Warn;
            reason  = $"coherence {score:P0} below warn threshold {_warnThreshold:P0}";
        }
        else
        {
            verdict = QualityVerdict.Pass;
            reason  = $"coherence {score:P0} healthy";
        }
        return Task.FromResult(new QualityCheckResult(Dimension, verdict, score, reason));
    }
}
