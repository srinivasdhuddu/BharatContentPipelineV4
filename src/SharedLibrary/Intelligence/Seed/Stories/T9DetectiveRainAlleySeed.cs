// Bharat Cinema OS — INTEL.7 (N20 Wave N20.3) — Third registered story seed.
//
// Story T9-detective-rain-alley. Demonstrates the universal-cast
// substrate (N18 Phase U Wave U.3 IIntelSeed seam) and the universal
// niche substrate (N20 Wave N20.2 string-keyed INicheRegistry seam)
// accepting a third, non-Hindu, non-Indian-rooted story without any
// edit to the substrate or to the closed Niche enum. Plugs into the
// IIntelSeedFactory seam exactly like the T7 and T8 factories.
//
// Setting: Late-night rainy back-alley in a generic city. A detective
// approaches an informant under neon signage; rain intensifies; the
// informant hands over a folded envelope; cut. Single-scene noir
// vignette in the NoirUrban niche family (string-keyed: "noir-urban").
//
// Zero overlap with the T7 pilot vocabulary AND zero overlap with the
// T8 fisherman vocabulary. This seed must pass the S11 ratchet regex
// (the pilot-token alternation defined in ProductPurityLockGate)
// without contributing new matches.
//
// Reason-trace Ns: cinema.intel.seed.story.t9.

using System;
using System.Collections.Generic;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Decisions;
using SharedLibrary.Intelligence.Determinism.V1;
using SharedLibrary.Intelligence.Feedback;
using SharedLibrary.Intelligence.Identity;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.Priority;

namespace SharedLibrary.Intelligence.Seed.Stories;

public sealed class T9DetectiveRainAlleySeedFactory : IIntelSeedFactory
{
    /// <summary>Stable job-id GUID for the T9 noir-urban seed bundle.</summary>
    public static readonly Guid NoirSampleJobId = new("33333333-4444-5555-6666-777777777777");

    public IIntelSeed Create() => new T9DetectiveRainAlleySeed();
}

internal sealed class T9DetectiveRainAlleySeed : IIntelSeed
{
    public static readonly Guid DetectiveId = new("cccccccc-0000-0000-0000-000000000001");
    public static readonly Guid InformantId = new("cccccccc-0000-0000-0000-000000000002");

    public Guid SampleJobId => T9DetectiveRainAlleySeedFactory.NoirSampleJobId;

    public IReadOnlyList<CharacterIdentity> Identities { get; } = new[]
    {
        new CharacterIdentity
        {
            Id = DetectiveId,
            CharacterName = "Detective",
            FaceEmbedding = IntelSeedData.SyntheticEmbedding(seed: 31, dim: 384),
            BodyProportions = new[] { 7.8f, 1.1f, 0.55f, 0.42f, 0.38f, 1.10f, 1.00f, 0.52f },
            CostumeProfile = "long dark trench coat, brimmed felt hat, leather notebook in left hand; #1A1A1A, #2B2B2B, #6B5A3E",
            StyleHash = "detective-anchor-v1-sha256:f2a91c7b3d804e51",
            LockedAtUtc = new DateTimeOffset(2026, 5, 31, 0, 0, 0, TimeSpan.Zero),
        },
        new CharacterIdentity
        {
            Id = InformantId,
            CharacterName = "Informant",
            FaceEmbedding = IntelSeedData.SyntheticEmbedding(seed: 37, dim: 384),
            BodyProportions = new[] { 7.2f, 0.95f, 0.50f, 0.38f, 0.34f, 1.02f, 0.92f, 0.48f },
            CostumeProfile = "grey hooded zip-up, dark slim trousers, folded envelope in right hand; #4A4A4A, #2E2E2E, #C9B98A",
            StyleHash = "informant-anchor-v1-sha256:5c3e9a02f1764b8d",
            LockedAtUtc = new DateTimeOffset(2026, 5, 31, 0, 0, 0, TimeSpan.Zero),
        },
    };

    public IReadOnlyList<SceneIntel> Scenes { get; } = new[]
    {
        new SceneIntel(SceneNumber: 1, Complexity: 0.55f, EmotionIntensity: 0.62f,
                       AssetAvailability: 0.78f, CostCeilingUsd: 0.45m),
    };

    public AssetPriorityGraph BuildAssetGraph() => new(
        T9DetectiveRainAlleySeedFactory.NoirSampleJobId,
        new[]
        {
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t9/asset", "char/detective"), T9DetectiveRainAlleySeedFactory.NoirSampleJobId, "char/detective",
                AssetTier.Critical, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 9f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t9/asset", "char/informant"), T9DetectiveRainAlleySeedFactory.NoirSampleJobId, "char/informant",
                AssetTier.Critical, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 8f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t9/asset", "bg/rain-alley-asphalt"), T9DetectiveRainAlleySeedFactory.NoirSampleJobId, "bg/rain-alley-asphalt",
                AssetTier.Critical, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 14f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t9/asset", "bg/fire-escape-silhouette"), T9DetectiveRainAlleySeedFactory.NoirSampleJobId, "bg/fire-escape-silhouette",
                AssetTier.Secondary, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: new[] { "bg/rain-alley-asphalt" }, EstimatedFetchSeconds: 7f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t9/asset", "prop/neon-sign-board"), T9DetectiveRainAlleySeedFactory.NoirSampleJobId, "prop/neon-sign-board",
                AssetTier.Secondary, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 6f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t9/asset", "prop/folded-envelope"), T9DetectiveRainAlleySeedFactory.NoirSampleJobId, "prop/folded-envelope",
                AssetTier.Secondary, EarliestNeededAtSeconds: 25f,
                DependsOnAssetKeys: new[] { "char/informant" }, EstimatedFetchSeconds: 3f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t9/asset", "atmos/rain-streaks"), T9DetectiveRainAlleySeedFactory.NoirSampleJobId, "atmos/rain-streaks",
                AssetTier.Low, EarliestNeededAtSeconds: 10f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 5f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t9/asset", "atmos/ambient-saxophone-cue"), T9DetectiveRainAlleySeedFactory.NoirSampleJobId, "atmos/ambient-saxophone-cue",
                AssetTier.Low, EarliestNeededAtSeconds: 40f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 4f),
        });

    public IReadOnlyList<DecisionTrainingExample> ColdStartTrainingExamples()
    {
        var t = new DateTimeOffset(2026, 5, 31, 0, 0, 0, TimeSpan.Zero);
        return new[]
        {
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t9/training", "RenderModeClassifier/scene-1"), DecisionHead.RenderModeClassifier,
                T9DetectiveRainAlleySeedFactory.NoirSampleJobId, 1, new[] { 0.55f, 0.62f, 0.78f, 0.45f, 2f, 1f }, Label: 0f, t, "seed:noir-rain-alley-vignette"),
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t9/training", "AssetReusePredictor/scene-1"), DecisionHead.AssetReusePredictor,
                T9DetectiveRainAlleySeedFactory.NoirSampleJobId, 1, new[] { 0.82f, 3f, 9f, 0f, 1f }, Label: 1f, t, "seed:noir-rain-alley-vignette"),
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t9/training", "SceneComplexityScorer/scene-1"), DecisionHead.SceneComplexityScorer,
                T9DetectiveRainAlleySeedFactory.NoirSampleJobId, 1, new[] { 110f, 2f, 1f, 0.78f, 5f }, Label: 0.60f, t, "seed:noir-rain-alley-vignette"),
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t9/training", "RetentionPredictor/scene-null"), DecisionHead.RetentionPredictor,
                T9DetectiveRainAlleySeedFactory.NoirSampleJobId, null, new[] { 130f, 0.55f, 1f, 5f, 0f }, Label: 0.62f, t, "seed:noir-rain-alley-vignette"),
        };
    }

    public IReadOnlyList<LabFeedbackEvent> LabFeedbackEvents()
    {
        var t = new DateTimeOffset(2026, 5, 31, 1, 0, 0, TimeSpan.Zero);
        return new[]
        {
            new LabFeedbackEvent(DeterministicRowIdAllocator.Derive("t9/feedback", "SlowScene/scene-1"), T9DetectiveRainAlleySeedFactory.NoirSampleJobId, 1, LabFeedbackKind.SlowScene,
                """{"oldDurationSec":4.0,"newDurationSec":5.5,"reason":"linger on envelope handoff"}""",
                t, "seed-operator"),
            new LabFeedbackEvent(DeterministicRowIdAllocator.Derive("t9/feedback", "PinRenderMode/scene-1"), T9DetectiveRainAlleySeedFactory.NoirSampleJobId, 1, LabFeedbackKind.PinRenderMode,
                """{"mode":"BlenderParametric","reason":"wet-asphalt reflections need ray-tracing"}""",
                t.AddSeconds(30), "seed-operator"),
            new LabFeedbackEvent(DeterministicRowIdAllocator.Derive("t9/feedback", "ApproveScene/scene-1"), T9DetectiveRainAlleySeedFactory.NoirSampleJobId, 1, LabFeedbackKind.ApproveScene,
                """{"reviewerScore":0.85}""",
                t.AddMinutes(2), "seed-operator"),
        };
    }
}
