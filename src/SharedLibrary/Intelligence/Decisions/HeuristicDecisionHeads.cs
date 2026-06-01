using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.Decisions;

/// <summary>
/// INTEL.3 — cold-start heuristic implementations.  Used by HARNESS
/// S07_Adaptive + the dummy seed until MLN.x trains real models on the
/// accrued <see cref="DecisionTrainingExample"/> rows.
/// </summary>
public sealed class HeuristicRenderModeClassifier : IRenderModeClassifier
{
    public DecisionPrediction Classify(Guid jobId, int sceneNumber, float[] features)
    {
        // [complexity, emotion, assetAvail, costCeiling, beats, chars]
        var complexity = features.ElementAtOrDefault(0);
        var emotion    = features.ElementAtOrDefault(1);
        var assetAvail = features.ElementAtOrDefault(2);
        var cost       = features.ElementAtOrDefault(3);

        int cls; float prob;
        if (cost < 0.50f)                                       { cls = 0; prob = 0.85f; }
        else if (emotion >= 0.75f && assetAvail < 0.40f)        { cls = 3; prob = 0.80f; }
        else if (complexity >= 0.70f && assetAvail >= 0.70f)    { cls = 2; prob = 0.78f; }
        else                                                    { cls = 1; prob = 0.70f; }

        return new DecisionPrediction(
            Guid.NewGuid(), DecisionHead.RenderModeClassifier, jobId, sceneNumber,
            cls, prob, prob, DateTimeOffset.UtcNow, "heuristic-cold-start");
    }

    public RenderMode AsRenderMode(int classIndex) => classIndex switch
    {
        0 => RenderMode.Slideshow,
        1 => RenderMode.Parallax2_5D,
        2 => RenderMode.BlenderParametric,
        3 => RenderMode.BlenderAutoDirected,
        _ => throw new ArgumentOutOfRangeException(nameof(classIndex)),
    };
}

public sealed class HeuristicAssetReusePredictor : IAssetReusePredictor
{
    public DecisionPrediction Predict(Guid jobId, int sceneNumber, float[] features)
    {
        // [cosineToPrompt, ageDays, reuseCount, tierIdx, styleHashMatch]
        var cosine = features.ElementAtOrDefault(0);
        var styleMatch = features.ElementAtOrDefault(4);
        var prob = Math.Clamp(0.6f * cosine + 0.4f * styleMatch, 0f, 1f);
        return new DecisionPrediction(
            Guid.NewGuid(), DecisionHead.AssetReusePredictor, jobId, sceneNumber,
            -1, prob, prob, DateTimeOffset.UtcNow, "heuristic-cold-start");
    }
}

public sealed class HeuristicSceneComplexityScorer : ISceneComplexityScorer
{
    public DecisionPrediction Score(Guid jobId, int sceneNumber, float[] features)
    {
        // [wordCount, beats, chars, motionPeak, assetCount]
        var words = features.ElementAtOrDefault(0);
        var beats = features.ElementAtOrDefault(1);
        var chars = features.ElementAtOrDefault(2);
        var motion = features.ElementAtOrDefault(3);
        var assets = features.ElementAtOrDefault(4);
        // Min-max-ish synthetic score with sane caps.
        var score = Math.Clamp(
            0.25f * Math.Min(1f, words / 120f)
          + 0.20f * Math.Min(1f, beats / 6f)
          + 0.20f * Math.Min(1f, chars / 4f)
          + 0.20f * motion
          + 0.15f * Math.Min(1f, assets / 8f),
            0f, 1f);
        return new DecisionPrediction(
            Guid.NewGuid(), DecisionHead.SceneComplexityScorer, jobId, sceneNumber,
            -1, score, 0.6f, DateTimeOffset.UtcNow, "heuristic-cold-start");
    }
}

public sealed class HeuristicRetentionPredictor : IRetentionPredictor
{
    public DecisionPrediction Predict(Guid jobId, float[] features)
    {
        // [durationSec, emotionVariance, narrativeArcType, firstHookSec, langCode]
        var duration = features.ElementAtOrDefault(0);
        var variance = features.ElementAtOrDefault(1);
        var hookSec = features.ElementAtOrDefault(3);
        // Shorter videos with strong early hooks + emotion variance retain better.
        var lengthPenalty = duration > 240f ? Math.Max(0f, 1f - (duration - 240f) / 600f) : 1f;
        var hookBonus = hookSec is >= 1f and <= 12f ? 1f : 0.7f;
        var auc = Math.Clamp(0.45f + 0.25f * variance + 0.20f * lengthPenalty + 0.10f * hookBonus, 0f, 1f);
        return new DecisionPrediction(
            Guid.NewGuid(), DecisionHead.RetentionPredictor, jobId, null,
            -1, auc, 0.55f, DateTimeOffset.UtcNow, "heuristic-cold-start");
    }
}
