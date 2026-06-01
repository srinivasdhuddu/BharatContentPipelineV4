// QG.2 — AcceptRateJudge: reads FB aggregator and Blocks if accept-rate < 0.3, Warns < 0.6.
// First judge that *closes the loop* — operator decisions captured at FB.0 are now actively
// blocking bad artefacts at QG. This is the innovation lock the platform was missing.
using System;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Quality.V1;
using SharedLibrary.Intelligence.Feedback;

namespace SharedLibrary.Intelligence.Quality;

public sealed class AcceptRateJudge : IQualityJudge
{
    public const double DefaultBlockThreshold = 0.30;
    public const double DefaultWarnThreshold  = 0.60;
    public const int    DefaultMinSampleSize  = 5;

    private readonly IFeedbackAggregator _aggregator;
    private readonly double _blockThreshold;
    private readonly double _warnThreshold;
    private readonly int _minSampleSize;

    public AcceptRateJudge(
        IFeedbackAggregator aggregator,
        double blockThreshold = DefaultBlockThreshold,
        double warnThreshold  = DefaultWarnThreshold,
        int    minSampleSize  = DefaultMinSampleSize)
    {
        _aggregator = aggregator ?? throw new ArgumentNullException(nameof(aggregator));
        if (blockThreshold < 0 || blockThreshold > 1) throw new ArgumentOutOfRangeException(nameof(blockThreshold));
        if (warnThreshold  < 0 || warnThreshold  > 1) throw new ArgumentOutOfRangeException(nameof(warnThreshold));
        if (warnThreshold < blockThreshold) throw new ArgumentException("warn must be >= block");
        _blockThreshold = blockThreshold;
        _warnThreshold  = warnThreshold;
        _minSampleSize  = minSampleSize;
    }

    public string Dimension => QualityDimensions.AcceptRate;

    public async Task<QualityCheckResult> JudgeAsync(QualityGateRequest request, CancellationToken ct = default)
    {
        var agg = await _aggregator.GetAsync(request.TargetType, request.TargetKey, ct).ConfigureAwait(false);
        if (agg is null || (agg.Accepts + agg.Rejects) < _minSampleSize)
        {
            return new QualityCheckResult(
                Dimension, QualityVerdict.Pass,
                Score: agg?.AcceptRate,
                Reason: $"insufficient sample (n={(agg?.Accepts + agg?.Rejects) ?? 0}, need {_minSampleSize}) — passing through");
        }

        double rate = agg.AcceptRate!.Value;
        if (rate < _blockThreshold)
            return new QualityCheckResult(Dimension, QualityVerdict.Block, rate,
                $"accept-rate {rate:P0} below block threshold {_blockThreshold:P0}");
        if (rate < _warnThreshold)
            return new QualityCheckResult(Dimension, QualityVerdict.Warn, rate,
                $"accept-rate {rate:P0} below warn threshold {_warnThreshold:P0}");
        return new QualityCheckResult(Dimension, QualityVerdict.Pass, rate,
            $"accept-rate {rate:P0} healthy");
    }
}
