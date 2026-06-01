using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharedLibrary.Narrative.Multilingual;

/// <summary>
/// BNOS Layer 8 / §H — loads <see cref="LanguageProfile"/> definitions from JSON.
///
/// <para>
/// Per master-doc §H, post-Commit 10 the only way to add a new language is to drop a
/// <c>LanguageProfile.{code}.json</c> file under
/// <c>SharedLibrary/Narrative/Multilingual/Profiles/</c> and register it as an embedded
/// resource. No code changes required.
/// </para>
/// <para>
/// Pure / deterministic / no I/O against the file system at runtime — JSON is shipped
/// as embedded resources from <c>SharedLibrary.csproj</c>.
/// </para>
/// </summary>
public static class LanguageProfileLoader
{
    private const string ResourcePrefix = "SharedLibrary.Narrative.Multilingual.Profiles.LanguageProfile.";
    private const string ResourceSuffix = ".json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Load an embedded profile by its language code (e.g. <c>"en-IN"</c>).</summary>
    public static LanguageProfile LoadEmbedded(string languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode))
            throw new ArgumentException("Language code must be non-empty.", nameof(languageCode));

        var asm = typeof(LanguageProfileLoader).Assembly;
        var resourceName = ResourcePrefix + languageCode + ResourceSuffix;
        using var stream = asm.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException(
                $"Embedded language profile not found: {resourceName}. " +
                $"Available: [{string.Join(", ", asm.GetManifestResourceNames().Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal)))}].",
                resourceName);
        using var reader = new StreamReader(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Parse and validate a <see cref="LanguageProfile"/> from a raw JSON string.</summary>
    public static LanguageProfile LoadFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        var dto = JsonSerializer.Deserialize<LanguageProfileDto>(json, JsonOptions)
            ?? throw new InvalidDataException("Language profile JSON deserialised to null.");

        if (string.IsNullOrWhiteSpace(dto.Code)) throw new InvalidDataException("LanguageProfile.code must be non-empty.");
        if (string.IsNullOrWhiteSpace(dto.DisplayName)) throw new InvalidDataException("LanguageProfile.displayName must be non-empty.");
        if (string.IsNullOrWhiteSpace(dto.Script)) throw new InvalidDataException("LanguageProfile.script must be non-empty.");
        if (string.IsNullOrWhiteSpace(dto.SilencePhoneme)) throw new InvalidDataException("LanguageProfile.silencePhoneme must be non-empty.");
        if (dto.Phonemes is null || dto.Phonemes.Count == 0)
            throw new InvalidDataException("LanguageProfile.phonemes must be a non-empty array.");

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in dto.Phonemes)
        {
            if (string.IsNullOrWhiteSpace(p))
                throw new InvalidDataException("LanguageProfile.phonemes must not contain empty entries.");
            if (!seen.Add(p))
                throw new InvalidDataException($"LanguageProfile.phonemes contains duplicate symbol '{p}'.");
        }
        if (!seen.Contains(dto.SilencePhoneme))
            throw new InvalidDataException(
                $"LanguageProfile.silencePhoneme '{dto.SilencePhoneme}' must appear in phonemes inventory.");

        return new LanguageProfile(
            Code: dto.Code,
            DisplayName: dto.DisplayName,
            Script: dto.Script,
            IsRtl: dto.IsRtl,
            IsLatinScript: dto.IsLatinScript,
            SilencePhoneme: dto.SilencePhoneme,
            Phonemes: dto.Phonemes.ToArray());
    }

    private sealed class LanguageProfileDto
    {
        public string Code { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string Script { get; set; } = "";
        public bool IsRtl { get; set; }
        public bool IsLatinScript { get; set; }
        public string SilencePhoneme { get; set; } = "_";
        public List<string>? Phonemes { get; set; }
    }
}
