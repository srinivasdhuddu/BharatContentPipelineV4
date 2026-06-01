namespace SharedLibrary.Errors;

/// <summary>
/// WIRE.5 — closed enumeration of every error code the platform returns across HTTP + AMQP.
/// Kept stable; codes are append-only (never renumber, never delete — deprecate by replacement).
///
/// The string value (not the C# name) is the wire identifier; clients pattern-match against it.
/// Categories follow a <c>{area}.{kind}</c> convention.
/// </summary>
public static class BharatErrorCode
{
    // ── transport / framing ───────────────────────────────────────────────────────────────
    public const string SchemaVersionMismatch = "transport.schema_version_mismatch";
    public const string MalformedEnvelope     = "transport.malformed_envelope";
    public const string CorrelationMissing    = "transport.correlation_missing";
    public const string UnsupportedMediaType  = "transport.unsupported_media_type";

    // ── authn / authz ─────────────────────────────────────────────────────────────────────
    public const string Unauthenticated       = "auth.unauthenticated";
    public const string Unauthorized          = "auth.unauthorized";
    public const string TokenExpired          = "auth.token_expired";

    // ── input validation ──────────────────────────────────────────────────────────────────
    public const string ValidationFailed      = "input.validation_failed";
    public const string ResourceNotFound      = "input.resource_not_found";
    public const string ResourceConflict      = "input.resource_conflict";
    public const string PreconditionFailed    = "input.precondition_failed";

    // ── pipeline state ────────────────────────────────────────────────────────────────────
    public const string JobStateInvalid       = "pipeline.job_state_invalid";
    public const string SagaStuck             = "pipeline.saga_stuck";
    public const string AssetReadinessTimeout = "pipeline.asset_readiness_timeout";
    public const string ProvenanceIncomplete  = "pipeline.provenance_incomplete";

    // ── render / blender ──────────────────────────────────────────────────────────────────
    public const string RenderEngineMismatch  = "render.engine_mismatch";
    public const string FfmpegFailed          = "render.ffmpeg_failed";
    public const string BlenderFailed         = "render.blender_failed";

    // ── upstream ──────────────────────────────────────────────────────────────────────────
    public const string AoaiFailed            = "upstream.aoai_failed";
    public const string SarvamFailed          = "upstream.sarvam_failed";
    public const string YouTubeUploadFailed   = "upstream.youtube_upload_failed";
    public const string UpstreamRateLimited   = "upstream.rate_limited";

    // ── infrastructure ────────────────────────────────────────────────────────────────────
    public const string DatabaseUnavailable   = "infra.database_unavailable";
    public const string RabbitMqUnavailable   = "infra.rabbitmq_unavailable";
    public const string RedisUnavailable      = "infra.redis_unavailable";
    public const string Timeout               = "infra.timeout";

    // ── catch-all ─────────────────────────────────────────────────────────────────────────
    public const string Internal              = "internal.unhandled";
}
