using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharedLibrary.Narrative.Performance;

/// <summary>
/// BNOS Layer 6 — JSON loader for <see cref="StyleProfile"/>.
///
/// Two ways in:
/// <list type="bullet">
///   <item><see cref="LoadEmbedded"/> — reads one of the canonical profiles shipped
///         as embedded resources of <c>SharedLibrary</c> (<c>IndianEpicDrama</c>, <c>Hollywood</c>).</item>
///   <item><see cref="LoadFromJson"/> — deserialises an arbitrary JSON payload.</item>
/// </list>
/// All loads are pure (no clock, no env). Throws on schema violations.
/// </summary>
public static class StyleProfileLoader
{
    /// <summary>The canonical Indian Epic Drama profile name.</summary>
    public const string IndianEpicDrama = "IndianEpicDrama";

    /// <summary>The canonical Hollywood profile name.</summary>
    public const string Hollywood = "Hollywood";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: true) },
    };

    /// <summary>
    /// Load one of the embedded canonical style profiles by name.
    /// </summary>
    /// <param name="name"><see cref="IndianEpicDrama"/> or <see cref="Hollywood"/> (case-insensitive).</param>
    /// <exception cref="FileNotFoundException">No matching embedded resource.</exception>
    public static StyleProfile LoadEmbedded(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var assembly = typeof(StyleProfileLoader).Assembly;
        var resourceName = $"SharedLibrary.Narrative.Performance.Profiles.StyleProfile.{name}.json";

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException(
                $"Embedded style profile '{name}' not found. Looked for resource '{resourceName}'. " +
                $"Available: {string.Join(", ", assembly.GetManifestResourceNames())}");
        using var reader = new StreamReader(stream);
        var json = reader.ReadToEnd();
        return LoadFromJson(json);
    }

    /// <summary>Deserialise a <see cref="StyleProfile"/> from a JSON document.</summary>
    /// <exception cref="JsonException">Invalid JSON shape.</exception>
    /// <exception cref="ArgumentException">Schema violation (empty name, no fallback, invalid clamps).</exception>
    public static StyleProfile LoadFromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);

        var dto = JsonSerializer.Deserialize<StyleProfileDto>(json, Options)
            ?? throw new JsonException("StyleProfile JSON deserialised to null.");

        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new ArgumentException("StyleProfile.Name must be non-empty.", nameof(json));
        }
        if (dto.Fallback is null)
        {
            throw new ArgumentException("StyleProfile.Fallback rule is required.", nameof(json));
        }

        var rules = (dto.Rules ?? new List<EmotionToShotRuleDto>())
            .Select(ToRule)
            .ToList()
            .AsReadOnly();

        return new StyleProfile(
            Name: dto.Name,
            Rules: rules,
            Fallback: ToRule(dto.Fallback));
    }

    private static EmotionToShotRule ToRule(EmotionToShotRuleDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Emotion))
        {
            throw new ArgumentException("EmotionToShotRule.Emotion must be non-empty.");
        }
        if (dto.LensMm <= 0)
        {
            throw new ArgumentException($"EmotionToShotRule.LensMm must be > 0 (got {dto.LensMm}).");
        }
        if (dto.MinDurationSeconds <= 0)
        {
            throw new ArgumentException($"EmotionToShotRule.MinDurationSeconds must be > 0 (got {dto.MinDurationSeconds}).");
        }
        if (dto.MaxDurationSeconds < dto.MinDurationSeconds)
        {
            throw new ArgumentException(
                $"EmotionToShotRule.MaxDurationSeconds ({dto.MaxDurationSeconds}) must be >= MinDurationSeconds ({dto.MinDurationSeconds}).");
        }

        return new EmotionToShotRule(
            Emotion: dto.Emotion,
            BeatKind: dto.BeatKind,
            ShotType: dto.ShotType,
            CameraMove: dto.CameraMove,
            LensMm: dto.LensMm,
            MinDurationSeconds: dto.MinDurationSeconds,
            MaxDurationSeconds: dto.MaxDurationSeconds,
            NotesTemplate: dto.NotesTemplate ?? string.Empty);
    }

    // ── JSON DTOs (internal — purely for deserialisation) ───────────────────────

    private sealed class StyleProfileDto
    {
        public string Name { get; set; } = string.Empty;
        public List<EmotionToShotRuleDto>? Rules { get; set; }
        public EmotionToShotRuleDto? Fallback { get; set; }
    }

    private sealed class EmotionToShotRuleDto
    {
        public string Emotion { get; set; } = string.Empty;
        public Script.BeatKind? BeatKind { get; set; }
        public ShotType ShotType { get; set; }
        public CameraMove CameraMove { get; set; }
        public int LensMm { get; set; }
        public int MinDurationSeconds { get; set; }
        public int MaxDurationSeconds { get; set; }
        public string? NotesTemplate { get; set; }
    }
}
