// INTEL.6 — EF row entities (storage shape).
// Domain records (CharacterIdentity, SceneRenderModeDecision, etc.) are kept
// JSON-free + array-friendly; persistence rows below denormalise arrays into
// JSON columns to keep the EF model simple.  Conversion helpers live next
// to each entity.

using SharedLibrary.Intelligence.Decisions;
using SharedLibrary.Intelligence.Feedback;
using SharedLibrary.Intelligence.Identity;
using SharedLibrary.Intelligence.Priority;
using System.Text.Json;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.Data;

public sealed class CharacterIdentityEntity
{
    public Guid Id { get; set; }
    public string CharacterName { get; set; } = "";
    public string FaceEmbeddingJson { get; set; } = "[]";
    public string BodyProportionsJson { get; set; } = "[]";
    public string CostumeProfile { get; set; } = "";
    public string StyleHash { get; set; } = "";
    public DateTimeOffset LockedAtUtc { get; set; }
    public int SchemaVersion { get; set; } = 1;

    public static CharacterIdentityEntity FromDomain(CharacterIdentity d) => new()
    {
        Id = d.Id == Guid.Empty ? Guid.NewGuid() : d.Id,
        CharacterName = d.CharacterName,
        FaceEmbeddingJson = JsonSerializer.Serialize(d.FaceEmbedding),
        BodyProportionsJson = JsonSerializer.Serialize(d.BodyProportions),
        CostumeProfile = d.CostumeProfile,
        StyleHash = d.StyleHash,
        LockedAtUtc = d.LockedAtUtc,
        SchemaVersion = d.SchemaVersion,
    };

    public CharacterIdentity ToDomain() => new()
    {
        Id = Id,
        CharacterName = CharacterName,
        FaceEmbedding = JsonSerializer.Deserialize<float[]>(FaceEmbeddingJson) ?? Array.Empty<float>(),
        BodyProportions = JsonSerializer.Deserialize<float[]>(BodyProportionsJson) ?? Array.Empty<float>(),
        CostumeProfile = CostumeProfile,
        StyleHash = StyleHash,
        LockedAtUtc = LockedAtUtc,
        SchemaVersion = SchemaVersion,
    };
}

public sealed class IdentityValidationEntity
{
    public Guid Id { get; set; }
    public Guid AnchorId { get; set; }
    public Guid CandidateId { get; set; }
    public float Score { get; set; }
    public IdentityVerdict Verdict { get; set; }
    public string ReasonsJson { get; set; } = "[]";
    public DateTimeOffset EvaluatedAtUtc { get; set; }
}

public sealed class SceneRenderPlanEntity
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public int SceneNumber { get; set; }
    public RenderMode ChosenMode { get; set; }
    public float Confidence { get; set; }
    public string RationaleJson { get; set; } = "[]";
    public DateTimeOffset PlannedAtUtc { get; set; }
}

public sealed class DecisionTrainingExampleEntity
{
    public Guid Id { get; set; }
    public DecisionHead Head { get; set; }
    public Guid JobId { get; set; }
    public int? SceneNumber { get; set; }
    public string FeaturesJson { get; set; } = "[]";
    public float Label { get; set; }
    public DateTimeOffset CapturedAtUtc { get; set; }
    public string Source { get; set; } = "";

    public static DecisionTrainingExampleEntity FromDomain(DecisionTrainingExample d) => new()
    {
        Id = d.Id == Guid.Empty ? Guid.NewGuid() : d.Id,
        Head = d.Head, JobId = d.JobId, SceneNumber = d.SceneNumber,
        FeaturesJson = JsonSerializer.Serialize(d.Features),
        Label = d.Label, CapturedAtUtc = d.CapturedAtUtc, Source = d.Source,
    };
}

public sealed class DecisionPredictionEntity
{
    public Guid Id { get; set; }
    public DecisionHead Head { get; set; }
    public Guid JobId { get; set; }
    public int? SceneNumber { get; set; }
    public int PredictedClass { get; set; }
    public float Probability { get; set; }
    public float Confidence { get; set; }
    public DateTimeOffset PredictedAtUtc { get; set; }
    public string Source { get; set; } = "";
}

public sealed class LabFeedbackEventEntity
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public int? SceneNumber { get; set; }
    public LabFeedbackKind Kind { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public DateTimeOffset CapturedAtUtc { get; set; }
    public string AuthorPrincipal { get; set; } = "";

    public static LabFeedbackEventEntity FromDomain(LabFeedbackEvent d) => new()
    {
        Id = d.Id == Guid.Empty ? Guid.NewGuid() : d.Id,
        JobId = d.JobId, SceneNumber = d.SceneNumber, Kind = d.Kind,
        PayloadJson = d.PayloadJson, CapturedAtUtc = d.CapturedAtUtc,
        AuthorPrincipal = d.AuthorPrincipal,
    };
}

public sealed class AssetPriorityNodeEntity
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public string AssetKey { get; set; } = "";
    public AssetTier Tier { get; set; }
    public float EarliestNeededAtSeconds { get; set; }
    public string DependsOnJson { get; set; } = "[]";
    public float EstimatedFetchSeconds { get; set; }

    public static AssetPriorityNodeEntity FromDomain(AssetPriorityNode d) => new()
    {
        Id = d.Id == Guid.Empty ? Guid.NewGuid() : d.Id,
        JobId = d.JobId, AssetKey = d.AssetKey, Tier = d.Tier,
        EarliestNeededAtSeconds = d.EarliestNeededAtSeconds,
        DependsOnJson = JsonSerializer.Serialize(d.DependsOnAssetKeys),
        EstimatedFetchSeconds = d.EstimatedFetchSeconds,
    };
}

public sealed class AssetReadinessEntryEntity
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public string AssetKey { get; set; } = "";
    public AssetTier Tier { get; set; }
    public float EarliestStartSeconds { get; set; }
    public float LatestStartSeconds { get; set; }
    public float SlackSeconds { get; set; }
    public bool IsOnCriticalPath { get; set; }
    public DateTimeOffset ComputedAtUtc { get; set; }
}
