// Bharat Cinema OS · E25 — Story DSL.
// Small declarative language: "<seconds>s <mood> <character> <virtue> <language>"
// → sealed PlanIntent record. Parser pure-static, deterministic.

namespace SharedLibrary.Intelligence.StoryDsl.V1;

public sealed record StoryDslPlanIntent(
    string Schema,
    string NormalizedSource,
    int DurationSeconds,
    string MoodTag,
    string CharacterTag,
    string VirtueTag,
    string LanguageTag,
    string SourceHashBlake2b,
    string PlanHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.dsl.plan.v1";
}
