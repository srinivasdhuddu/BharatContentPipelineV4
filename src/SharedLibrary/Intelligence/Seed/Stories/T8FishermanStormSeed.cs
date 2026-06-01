// Bharat Cinema OS — INTEL.7 (N19 Wave N19.2) — Second registered story seed.
//
// Story T8-fisherman-storm. Demonstrates the universal-cast substrate
// (built in N18 Phase U Wave U.3) accepting a second, genre-different
// story without any edit to the substrate. Plugs into the
// `IIntelSeedFactory` seam exactly like `T7KrishnaArjunaSeedFactory`.
//
// Setting: Indian coastal village at sunset. A weathered fisherman and
// a small child watch a storm roll in over the sea; the fisherman
// secures his small wooden boat while the child retreats to safety.
// Single-scene moral vignette in the MoralStories niche family.
//
// Zero overlap with the T7 pilot vocabulary — this seed must pass the
// S11 ratchet regex (the pilot-token alternation defined in
// ProductPurityLockGate) without contributing new matches. That is the
// entire point of N19.
//
// Reason-trace Ns: cinema.intel.seed.story.t8.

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

public sealed class T8FishermanStormSeedFactory : IIntelSeedFactory
{
    /// <summary>Stable job-id GUID for the T8 coastal-storm seed bundle.</summary>
    public static readonly Guid CoastalSampleJobId = new("22222222-3333-4444-5555-666666666666");

    public IIntelSeed Create() => new T8FishermanStormSeed();
}

internal sealed class T8FishermanStormSeed : IIntelSeed
{
    public static readonly Guid FishermanId = new("bbbbbbbb-0000-0000-0000-000000000001");
    public static readonly Guid ChildId     = new("bbbbbbbb-0000-0000-0000-000000000002");

    public Guid SampleJobId => T8FishermanStormSeedFactory.CoastalSampleJobId;

    public IReadOnlyList<CharacterIdentity> Identities { get; } = new[]
    {
        new CharacterIdentity
        {
            Id = FishermanId,
            CharacterName = "Fisherman",
            FaceEmbedding = IntelSeedData.SyntheticEmbedding(seed: 23, dim: 384),
            BodyProportions = new[] { 7.6f, 1.0f, 0.52f, 0.40f, 0.36f, 1.08f, 0.98f, 0.51f },
            CostumeProfile = "weathered cotton lungi, knotted shirt, woven sash; #8B5A2B, #4F4032, #C8A472",
            StyleHash = "fisherman-anchor-v1-sha256:1c4d8a6e2f0b73a5",
            LockedAtUtc = new DateTimeOffset(2026, 5, 31, 0, 0, 0, TimeSpan.Zero),
        },
        new CharacterIdentity
        {
            Id = ChildId,
            CharacterName = "Child",
            FaceEmbedding = IntelSeedData.SyntheticEmbedding(seed: 29, dim: 384),
            BodyProportions = new[] { 4.4f, 0.6f, 0.45f, 0.36f, 0.34f, 0.92f, 0.78f, 0.46f },
            CostumeProfile = "simple sleeveless shirt, knee-length wrap, empty water gourd; #F5E1B2, #6F8FAF, #A0522D",
            StyleHash = "child-anchor-v1-sha256:7e0b3d52c1f4986a",
            LockedAtUtc = new DateTimeOffset(2026, 5, 31, 0, 0, 0, TimeSpan.Zero),
        },
    };

    public IReadOnlyList<SceneIntel> Scenes { get; } = new[]
    {
        new SceneIntel(SceneNumber: 1, Complexity: 0.45f, EmotionIntensity: 0.70f,
                       AssetAvailability: 0.85f, CostCeilingUsd: 0.40m),
    };

    public AssetPriorityGraph BuildAssetGraph() => new(
        T8FishermanStormSeedFactory.CoastalSampleJobId,
        new[]
        {
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t8/asset", "char/fisherman"), T8FishermanStormSeedFactory.CoastalSampleJobId, "char/fisherman",
                AssetTier.Critical, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 8f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t8/asset", "char/child"), T8FishermanStormSeedFactory.CoastalSampleJobId, "char/child",
                AssetTier.Critical, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 7f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t8/asset", "prop/wooden-boat"), T8FishermanStormSeedFactory.CoastalSampleJobId, "prop/wooden-boat",
                AssetTier.Critical, EarliestNeededAtSeconds: 30f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 10f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t8/asset", "prop/folded-fishing-net"), T8FishermanStormSeedFactory.CoastalSampleJobId, "prop/folded-fishing-net",
                AssetTier.Secondary, EarliestNeededAtSeconds: 30f,
                DependsOnAssetKeys: new[] { "char/fisherman" }, EstimatedFetchSeconds: 4f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t8/asset", "bg/coastal-village"), T8FishermanStormSeedFactory.CoastalSampleJobId, "bg/coastal-village",
                AssetTier.Secondary, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 16f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t8/asset", "bg/storm-horizon-sky"), T8FishermanStormSeedFactory.CoastalSampleJobId, "bg/storm-horizon-sky",
                AssetTier.Secondary, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: new[] { "bg/coastal-village" }, EstimatedFetchSeconds: 9f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t8/asset", "atmos/wave-spray"), T8FishermanStormSeedFactory.CoastalSampleJobId, "atmos/wave-spray",
                AssetTier.Low, EarliestNeededAtSeconds: 20f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 5f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t8/asset", "atmos/distant-thunder"), T8FishermanStormSeedFactory.CoastalSampleJobId, "atmos/distant-thunder",
                AssetTier.Low, EarliestNeededAtSeconds: 45f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 4f),
        });

    public IReadOnlyList<DecisionTrainingExample> ColdStartTrainingExamples()
    {
        var t = new DateTimeOffset(2026, 5, 31, 0, 0, 0, TimeSpan.Zero);
        return new[]
        {
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t8/training", "RenderModeClassifier/scene-1"), DecisionHead.RenderModeClassifier,
                T8FishermanStormSeedFactory.CoastalSampleJobId, 1, new[] { 0.45f, 0.70f, 0.85f, 0.40f, 3f, 1f }, Label: 0f, t, "seed:coastal-storm-vignette"),
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t8/training", "AssetReusePredictor/scene-1"), DecisionHead.AssetReusePredictor,
                T8FishermanStormSeedFactory.CoastalSampleJobId, 1, new[] { 0.88f, 4f, 10f, 0f, 1f }, Label: 1f, t, "seed:coastal-storm-vignette"),
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t8/training", "SceneComplexityScorer/scene-1"), DecisionHead.SceneComplexityScorer,
                T8FishermanStormSeedFactory.CoastalSampleJobId, 1, new[] { 95f, 3f, 1f, 0.85f, 4f }, Label: 0.55f, t, "seed:coastal-storm-vignette"),
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t8/training", "RetentionPredictor/scene-null"), DecisionHead.RetentionPredictor,
                T8FishermanStormSeedFactory.CoastalSampleJobId, null, new[] { 120f, 0.58f, 1f, 4f, 0f }, Label: 0.68f, t, "seed:coastal-storm-vignette"),
        };
    }

    public IReadOnlyList<LabFeedbackEvent> LabFeedbackEvents()
    {
        var t = new DateTimeOffset(2026, 5, 31, 1, 0, 0, TimeSpan.Zero);
        return new[]
        {
            new LabFeedbackEvent(DeterministicRowIdAllocator.Derive("t8/feedback", "SlowScene/scene-1"), T8FishermanStormSeedFactory.CoastalSampleJobId, 1, LabFeedbackKind.SlowScene,
                """{"oldDurationSec":4.0,"newDurationSec":6.0,"reason":"linger on the child's reaction"}""",
                t, "seed-operator"),
            new LabFeedbackEvent(DeterministicRowIdAllocator.Derive("t8/feedback", "PinRenderMode/scene-1"), T8FishermanStormSeedFactory.CoastalSampleJobId, 1, LabFeedbackKind.PinRenderMode,
                """{"mode":"BlenderParametric","reason":"boat needs water-surface depth"}""",
                t.AddSeconds(30), "seed-operator"),
            new LabFeedbackEvent(DeterministicRowIdAllocator.Derive("t8/feedback", "ApproveScene/scene-1"), T8FishermanStormSeedFactory.CoastalSampleJobId, 1, LabFeedbackKind.ApproveScene,
                """{"reviewerScore":0.88}""",
                t.AddMinutes(2), "seed-operator"),
        };
    }
}
