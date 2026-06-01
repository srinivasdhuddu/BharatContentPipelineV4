using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.Decisions;

/// <summary>
/// INTEL.3 — head 1.  Picks render mode for a scene.  Backs gap 2's
/// <c>MlSceneRenderModePlanner</c>.  Feature layout (locked at MLN.0):
///     [Complexity, EmotionIntensity, AssetAvailability, CostCeilingUsd, BeatCount, CharacterCount].
/// Output classes (locked): 0=Slideshow, 1=Parallax2_5D, 2=BlenderParametric, 3=BlenderAutoDirected.
/// </summary>
public interface IRenderModeClassifier
{
    DecisionPrediction Classify(Guid jobId, int sceneNumber, float[] features);
    RenderMode AsRenderMode(int classIndex);
}

/// <summary>
/// INTEL.3 — head 2.  Predicts whether a candidate asset (by manifest hash)
/// will satisfy the requesting scene without regeneration.  Feature layout:
///     [CosineToScenePrompt, AssetAgeDays, ReuseCount, TierIndex, StyleHashMatch].
/// Output: scalar probability ∈ [0,1] — caller picks reuse threshold (default 0.70).
/// </summary>
public interface IAssetReusePredictor
{
    DecisionPrediction Predict(Guid jobId, int sceneNumber, float[] features);
}

/// <summary>
/// INTEL.3 — head 3.  Scores a scene's complexity in [0,1].  Drives cost
/// ceiling allocation + queue priority.  Feature layout:
///     [WordCount, BeatCount, CharacterCount, MotionPeakIntensity, AssetCount].
/// </summary>
public interface ISceneComplexityScorer
{
    DecisionPrediction Score(Guid jobId, int sceneNumber, float[] features);
}

/// <summary>
/// INTEL.3 — head 4 (NEW capability).  Predicts YouTube retention curve
/// AUC ∈ [0,1] for the locked timeline.  Feature layout:
///     [DurationSec, EmotionVariance, NarrativeArcType, FirstHookSec, LanguageCode].
/// Backs the Approval UI's "release-ready?" gate.
/// </summary>
public interface IRetentionPredictor
{
    DecisionPrediction Predict(Guid jobId, float[] features);
}
