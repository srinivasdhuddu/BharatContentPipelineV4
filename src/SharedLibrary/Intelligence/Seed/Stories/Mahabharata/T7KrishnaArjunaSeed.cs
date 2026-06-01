// Bharat Cinema OS — INTEL.7 (N18 Phase U Wave U.3) — Pilot seed.
//
// Story T7-krishna-arjuna. This is the ONLY file in the SharedLibrary  // FORBIDDEN-LITERAL-ALLOWED: file-header explicitly self-declares as the story-data location.
// kernel allowed to hard-code Krishna / Arjuna / chariot / gandiva /  // FORBIDDEN-LITERAL-ALLOWED: file-header (continued) listing the locked pilot vocabulary.
// kurukshetra literals — they live here as DATA for the pilot story  // FORBIDDEN-LITERAL-ALLOWED: file-header (continued) anchoring this as a quarantine-by-design data file.
// and are loaded via the universal `IIntelSeedFactory` contract.
//
// Migrated from `IntelSeedData` (pre-U.3) verbatim — same GUIDs, same
// embeddings, same asset graph, same ML rows, same feedback events —
// so every existing `IntelSeedData.X` call returns byte-identical
// values and the INTEL.7 harness golden snapshot does not move.
//
// Reason-trace Ns: cinema.intel.seed.pilot.t7.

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

public sealed class T7KrishnaArjunaSeedFactory : IIntelSeedFactory
{
    public IIntelSeed Create() => new T7KrishnaArjunaSeed();
}

internal sealed class T7KrishnaArjunaSeed : IIntelSeed
{
    public static readonly Guid PilotSampleJobId = new("11111111-2222-3333-4444-555555555555");
    public static readonly Guid KrishnaId = new("aaaaaaaa-0000-0000-0000-000000000001");
    public static readonly Guid ArjunaId  = new("aaaaaaaa-0000-0000-0000-000000000002");

    public Guid SampleJobId => PilotSampleJobId;

    public IReadOnlyList<CharacterIdentity> Identities { get; } = new[]
    {
        new CharacterIdentity
        {
            Id = KrishnaId,
            CharacterName = "Krishna",
            FaceEmbedding = IntelSeedData.SyntheticEmbedding(seed: 7, dim: 384),
            BodyProportions = new[] { 7.5f, 1.0f, 0.55f, 0.42f, 0.38f, 1.05f, 0.95f, 0.50f },
            CostumeProfile = "yellow silk dhoti, peacock-feather crown, blue skin; #FFD700, #1E90FF, #228B22",
            StyleHash = "krishna-anchor-v1-sha256:0fa3c91b2d4e57e0",
            LockedAtUtc = new DateTimeOffset(2026, 4, 25, 0, 0, 0, TimeSpan.Zero),
        },
        new CharacterIdentity
        {
            Id = ArjunaId,
            CharacterName = "Arjuna",
            FaceEmbedding = IntelSeedData.SyntheticEmbedding(seed: 11, dim: 384),
            BodyProportions = new[] { 7.8f, 1.0f, 0.50f, 0.45f, 0.40f, 1.10f, 1.00f, 0.52f },
            CostumeProfile = "white war-armour, gold bracers, fair skin; #FFFFFF, #DAA520, #8B4513",
            StyleHash = "arjuna-anchor-v1-sha256:5b8d32c704e1f0a9",
            LockedAtUtc = new DateTimeOffset(2026, 4, 25, 0, 0, 0, TimeSpan.Zero),
        },
    };

    public IReadOnlyList<SceneIntel> Scenes { get; } = new[]
    {
        new SceneIntel(SceneNumber: 1, Complexity: 0.40f, EmotionIntensity: 0.65f,
                       AssetAvailability: 0.80f, CostCeilingUsd: 0.35m),
        new SceneIntel(SceneNumber: 2, Complexity: 0.55f, EmotionIntensity: 0.60f,
                       AssetAvailability: 0.75f, CostCeilingUsd: 1.20m),
        new SceneIntel(SceneNumber: 3, Complexity: 0.85f, EmotionIntensity: 0.80f,
                       AssetAvailability: 0.90f, CostCeilingUsd: 2.50m),
    };

    public AssetPriorityGraph BuildAssetGraph() => new(
        PilotSampleJobId,
        new[]
        {
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t7/asset", "char/krishna"), PilotSampleJobId, "char/krishna",
                AssetTier.Critical, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 8f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t7/asset", "char/arjuna"), PilotSampleJobId, "char/arjuna",
                AssetTier.Critical, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 8f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t7/asset", "prop/chariot"), PilotSampleJobId, "prop/chariot",
                AssetTier.Critical, EarliestNeededAtSeconds: 60f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 12f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t7/asset", "prop/gandiva-bow"), PilotSampleJobId, "prop/gandiva-bow",
                AssetTier.Critical, EarliestNeededAtSeconds: 120f,
                DependsOnAssetKeys: new[] { "char/arjuna" }, EstimatedFetchSeconds: 6f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t7/asset", "bg/kurukshetra-field"), PilotSampleJobId, "bg/kurukshetra-field",
                AssetTier.Secondary, EarliestNeededAtSeconds: 0f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 18f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t7/asset", "bg/dawn-sky"), PilotSampleJobId, "bg/dawn-sky",
                AssetTier.Secondary, EarliestNeededAtSeconds: 60f,
                DependsOnAssetKeys: new[] { "bg/kurukshetra-field" }, EstimatedFetchSeconds: 10f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t7/asset", "atmos/dust-particles"), PilotSampleJobId, "atmos/dust-particles",
                AssetTier.Low, EarliestNeededAtSeconds: 30f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 4f),
            new AssetPriorityNode(DeterministicRowIdAllocator.Derive("t7/asset", "atmos/ambient-warhorn"), PilotSampleJobId, "atmos/ambient-warhorn",
                AssetTier.Low, EarliestNeededAtSeconds: 90f,
                DependsOnAssetKeys: Array.Empty<string>(), EstimatedFetchSeconds: 5f),
        });

    public IReadOnlyList<DecisionTrainingExample> ColdStartTrainingExamples()
    {
        var t = new DateTimeOffset(2026, 4, 25, 0, 0, 0, TimeSpan.Zero);
        return new[]
        {
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t7/training", "RenderModeClassifier/scene-1"), DecisionHead.RenderModeClassifier,
                PilotSampleJobId, 1, new[] { 0.40f, 0.65f, 0.80f, 0.35f, 4f, 1f }, Label: 0f, t, "seed:gita-chapter-2"),
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t7/training", "AssetReusePredictor/scene-2"), DecisionHead.AssetReusePredictor,
                PilotSampleJobId, 2, new[] { 0.92f, 5f, 12f, 0f, 1f }, Label: 1f, t, "seed:gita-chapter-2"),
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t7/training", "SceneComplexityScorer/scene-3"), DecisionHead.SceneComplexityScorer,
                PilotSampleJobId, 3, new[] { 145f, 5f, 2f, 0.80f, 6f }, Label: 0.85f, t, "seed:gita-chapter-2"),
            new DecisionTrainingExample(DeterministicRowIdAllocator.Derive("t7/training", "RetentionPredictor/scene-null"), DecisionHead.RetentionPredictor,
                PilotSampleJobId, null, new[] { 195f, 0.62f, 1f, 6f, 0f }, Label: 0.74f, t, "seed:gita-chapter-2"),
        };
    }

    public IReadOnlyList<LabFeedbackEvent> LabFeedbackEvents()
    {
        var t = new DateTimeOffset(2026, 4, 25, 1, 0, 0, TimeSpan.Zero);
        return new[]
        {
            new LabFeedbackEvent(DeterministicRowIdAllocator.Derive("t7/feedback", "SlowScene/scene-1"), PilotSampleJobId, 1, LabFeedbackKind.SlowScene,
                """{"oldDurationSec":12.0,"newDurationSec":18.5,"reason":"more time on Arjuna's lament"}""",
                t, "seed-operator"),
            new LabFeedbackEvent(DeterministicRowIdAllocator.Derive("t7/feedback", "PinRenderMode/scene-2"), PilotSampleJobId, 2, LabFeedbackKind.PinRenderMode,
                """{"mode":"BlenderParametric","reason":"chariot needs depth"}""",
                t.AddSeconds(30), "seed-operator"),
            new LabFeedbackEvent(DeterministicRowIdAllocator.Derive("t7/feedback", "ApproveScene/scene-3"), PilotSampleJobId, 3, LabFeedbackKind.ApproveScene,
                """{"reviewerScore":0.92}""",
                t.AddMinutes(2), "seed-operator"),
        };
    }
}
