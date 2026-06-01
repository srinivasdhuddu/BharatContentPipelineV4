namespace SharedLibrary.HttpClients;

/// <summary>
/// Canonical named-HttpClient identifiers for service-to-service calls.
///
/// CL.8 — single source of truth. Use these constants instead of magic strings:
///     <c>_http.CreateClient(ServiceNames.AssetFactory)</c>
///
/// The string values are also the **config keys** (under <c>Services:</c>) and
/// match the docker-compose service names so the default DNS URL resolves to
/// <c>http://{lowercase-service-name}:8080</c>.
/// </summary>
public static class ServiceNames
{
    public const string Script           = "ScriptService";
    public const string Translation      = "TranslationService";
    public const string Voice            = "VoiceService";
    public const string Bgm              = "BgmService";
    public const string AssetFactory     = "AssetFactoryService";
    public const string Timeline         = "TimelineService";
    public const string CinematicRender  = "CinematicRenderService";
    public const string SceneIntelligence= "SceneIntelligenceService";
    public const string Style            = "StyleService";
    public const string Content          = "ContentService";
    public const string YouTube          = "YouTubeService";
    public const string Lab              = "LabService";
    public const string Orchestrator     = "OrchestratorService";
    public const string Narrative        = "NarrativeService";

    // BNOS Commit 2 — IntelligenceService (single writer for `intel.*` schema, ADR-0010).
    public const string Intelligence     = "IntelligenceService";

    // BNOS Commit 8b — ValidationService (objective post-render scoring, "critic's ask").
    public const string Validation       = "ValidationService";

    // Future services (added during AI / VL milestones — not present yet):
    public const string AssetIntelligence = "AssetIntelligenceService";
    public const string VideoLab          = "VideoLabService";
}
