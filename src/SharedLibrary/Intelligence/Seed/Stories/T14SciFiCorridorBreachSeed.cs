// Bharat Cinema OS — INTEL.8 (N23 Wave N23.3) — Fourth registered story seed.
//
// Story T14-scifi-corridor-breach. Pushes the U.3 IIntelSeed seam
// from N=3 to N=4 with a sci-fi tenant that is neither Indian-mythic
// nor noir-detective — proves the substrate accepts arbitrary
// story-domains.
//
// Setting: Pressurised industrial corridor on a station deck. An
// Engineer responds to a klaxon and approaches a holographic
// console while a reconnaissance Drone hovers alongside. Single-
// scene sci-fi vignette in the SciFiCorridor niche family
// (string-keyed: "scifi-corridor").
//
// Zero overlap with T7 pilot vocabulary, T8 fisherman vocabulary,
// AND T9 noir vocabulary. Must pass the S11 ratchet regex without
// contributing new matches.
//
// Reason-trace Ns: cinema.intel.seed.story.t14.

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

public sealed class T14SciFiCorridorBreachSeedFactory : IIntelSeedFactory
{
    /// <summary>Stable job-id GUID for the T14 sci-fi seed bundle.</summary>
    public static readonly Guid SciFiSampleJobId = new("44444444-5555-6666-7777-888888888888");

    public IIntelSeed Create() => new T14SciFiCorridorBreachSeed();
}

internal sealed class T14SciFiCorridorBreachSeed : IIntelSeed
{
    public static readonly Guid EngineerId = new("dddddddd-0000-0000-0000-000000000001");
    public static readonly Guid DroneId = new("dddddddd-0000-0000-0000-000000000002");

    public Guid SampleJobId => T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId;

    public IReadOnlyList<CharacterIdentity> Identities { get; } = new[]
    {
        new CharacterIdentity
        {
            Id = EngineerId,
            CharacterName = "Engineer",
            FaceEmbedding = IntelSeedData.SyntheticEmbedding(seed: 41, dim: 384),
            BodyProportions = new[] { 7.6f, 1.05f, 0.54f, 0.41f, 0.37f, 1.08f, 0.98f, 0.51f },
            CostumeProfile = "grey utility jumpsuit, hard-shell visor pushed up, magnetic tool belt; #5A5F66, #2A2D32, #FFB020",
            StyleHash = "engineer-anchor-v1-sha256:9a4f1c802b6d3e75",
            LockedAtUtc = new DateTimeOffset(2026, 5, 31, 0, 0, 0, TimeSpan.Zero),
        },
        new CharacterIdentity
        {
            Id = DroneId,
            CharacterName = "Drone",
            FaceEmbedding = IntelSeedData.SyntheticEmbedding(seed: 43, dim: 384),
            BodyProportions = new[] { 0.35f, 0.35f, 0.35f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f },
            CostumeProfile = "matte-grey reconnaissance sphere, single cyan optical lens, twin antenna stubs; #303338, #18D8E8, #707880",
            StyleHash = "drone-anchor-v1-sha256:6b0e3d918c2f4a51",
            LockedAtUtc = new DateTimeOffset(2026, 5, 31, 0, 0, 0, TimeSpan.Zero),
        },
    };

    public IReadOnlyList<SceneIntel> Scenes { get; } = new[]
    {
        new SceneIntel(SceneNumber: 1, Complexity: 0.58f, EmotionIntensity: 0.65f,
                       AssetAvailability: 0.80f, CostCeilingUsd: 0.48m),
    };

    public AssetPriorityGraph BuildAssetGraph() => new(
        T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId,
        new[]
        {
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t14/asset", "char/engineer"), T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId, "char/engineer",
                AssetTier.Critical, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 9f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t14/asset", "char/drone"), T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId, "char/drone",
                AssetTier.Critical, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 7f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t14/asset", "bg/corridor-floor-plate"), T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId, "bg/corridor-floor-plate",
                AssetTier.Critical, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 12f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t14/asset", "bg/ceiling-pipe-rack"), T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId, "bg/ceiling-pipe-rack",
                AssetTier.Secondary, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: new[] { "bg/corridor-floor-plate" }, EstimatedFetchSeconds: 8f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t14/asset", "prop/blast-door-panel"), T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId, "prop/blast-door-panel",
                AssetTier.Secondary, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 6f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t14/asset", "prop/holographic-console"), T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId, "prop/holographic-console",
                AssetTier.Secondary, EarliestNeededAtSeconds: 25f,
                DependsOnAssetKeys: new[] { "char/engineer" }, EstimatedFetchSeconds: 4f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t14/asset", "atmos/klaxon-strobe"), T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId, "atmos/klaxon-strobe",
                AssetTier.Low, EarliestNeededAtSeconds: 10f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 5f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t14/asset", "atmos/ventilation-steam"), T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId, "atmos/ventilation-steam",
                AssetTier.Low, EarliestNeededAtSeconds: 40f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 4f),
        });

    public IReadOnlyList<DecisionTrainingExample> ColdStartTrainingExamples()
    {
        var t = new DateTimeOffset(2026, 5, 31, 0, 0, 0, TimeSpan.Zero);
        return new[]
        {
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t14/training", "RenderModeClassifier/scene-1"), DecisionHead.RenderModeClassifier,
                T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId, 1, new[] { 0.58f, 0.65f, 0.80f, 0.48f, 2f, 1f }, Label: 0f, t, "seed:scifi-corridor-breach-vignette"),
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t14/training", "AssetReusePredictor/scene-1"), DecisionHead.AssetReusePredictor,
                T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId, 1, new[] { 0.84f, 3f, 8f, 0f, 1f }, Label: 1f, t, "seed:scifi-corridor-breach-vignette"),
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t14/training", "SceneComplexityScorer/scene-1"), DecisionHead.SceneComplexityScorer,
                T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId, 1, new[] { 115f, 2f, 1f, 0.80f, 5f }, Label: 0.62f, t, "seed:scifi-corridor-breach-vignette"),
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t14/training", "RetentionPredictor/scene-null"), DecisionHead.RetentionPredictor,
                T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId, null, new[] { 135f, 0.58f, 1f, 5f, 0f }, Label: 0.66f, t, "seed:scifi-corridor-breach-vignette"),
        };
    }

    public IReadOnlyList<LabFeedbackEvent> LabFeedbackEvents()
    {
        var t = new DateTimeOffset(2026, 5, 31, 1, 0, 0, TimeSpan.Zero);
        return new[]
        {
            new LabFeedbackEvent(DeterministicRowIdAllocator.Derive("t14/feedback", "SlowScene/scene-1"), T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId, 1, LabFeedbackKind.SlowScene,
                """{"oldDurationSec":4.0,"newDurationSec":5.5,"reason":"linger on holographic console activation"}""",
                t, "seed-operator"),
            new LabFeedbackEvent(DeterministicRowIdAllocator.Derive("t14/feedback", "PinRenderMode/scene-1"), T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId, 1, LabFeedbackKind.PinRenderMode,
                """{"mode":"BlenderParametric","reason":"cyan emissive console + amber strobe need ray-tracing"}""",
                t.AddSeconds(30), "seed-operator"),
            new LabFeedbackEvent(DeterministicRowIdAllocator.Derive("t14/feedback", "ApproveScene/scene-1"), T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId, 1, LabFeedbackKind.ApproveScene,
                """{"reviewerScore":0.86}""",
                t.AddMinutes(2), "seed-operator"),
        };
    }
}
