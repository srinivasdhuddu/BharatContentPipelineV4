// ALS2-1 — Asset Library v2 Stage-2 · Manifest DTOs.
//
// Schema-versioned, JSON-byte-stable DTOs render manifests embed
// under the assetResolutionTrace[] field.  Sealed records,
// primary-ctor only.  No business logic — pure data.
//
// Why a separate DTO instead of serialising ResolutionTrace directly:
//   • ResolutionTrace.Entries is an ImmutableArray<abstract record> —
//     polymorphic union types don't round-trip cleanly through
//     System.Text.Json without a JsonPolymorphic discriminator
//     applied carefully.  This DTO flattens the union into a
//     "verdict" string + nullable-rich shape that survives any JSON
//     pipeline (camelCase OR PascalCase) without configuration.
//   • Schema versioning lives on the DTO, not on the contract — the
//     contract evolves freely; the DTO bumps SchemaVersion when the
//     manifest grammar changes.
//
// Reason-trace fields preserved verbatim so the manifest grep
// contract ("every entry's Reason starts with asset.dispatch.<engine>")
// holds across serialisation boundaries.

using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace SharedLibrary.Intelligence.Assets.V2.Librarian;

/// <summary>
/// Single entry in <c>manifest.assetResolutionTrace[]</c>.  One per
/// input <see cref="Search.AssetSearchSpec"/>, same order as the
/// dispatcher's request.
/// </summary>
public sealed record AssetResolutionTraceEntryDto(
    [property: JsonPropertyName("verdict")]          string Verdict,
    [property: JsonPropertyName("specKind")]         string SpecKind,
    [property: JsonPropertyName("specBcp47")]        string SpecBcp47,
    [property: JsonPropertyName("specName")]         string? SpecName,
    [property: JsonPropertyName("resolvedAssetId")]  string? ResolvedAssetId,
    [property: JsonPropertyName("resolvedName")]     string? ResolvedName,
    [property: JsonPropertyName("resolvedPath")]     string? ResolvedPath,
    [property: JsonPropertyName("score")]            int? Score,
    [property: JsonPropertyName("ascendDistance")]   int? AscendDistance,
    [property: JsonPropertyName("createdNewRow")]    bool? CreatedNewRow,
    [property: JsonPropertyName("reason")]           string Reason);

/// <summary>
/// The full <c>manifest.assetResolutionTrace[]</c> envelope.  Embed the
/// whole record under that key in the render manifest.
/// </summary>
public sealed record AssetResolutionManifestDto(
    [property: JsonPropertyName("schemaVersion")]      int SchemaVersion,
    [property: JsonPropertyName("dispatcher")]         string Dispatcher,
    [property: JsonPropertyName("entries")]            ImmutableArray<AssetResolutionTraceEntryDto> Entries,
    [property: JsonPropertyName("resolvedCount")]      int ResolvedCount,
    [property: JsonPropertyName("generatedCount")]     int GeneratedCount,
    [property: JsonPropertyName("blockedCount")]       int BlockedCount,
    [property: JsonPropertyName("factoryRefusedCount")]int FactoryRefusedCount,
    [property: JsonPropertyName("allOk")]              bool AllOk,
    [property: JsonPropertyName("batchReason")]        string BatchReason);

/// <summary>
/// Pure-static mapper from <see cref="ResolutionTrace"/> to the
/// schema-versioned DTO.  No clock, no PRNG.
/// </summary>
public static class AssetResolutionManifestMapper
{
    /// <summary>Current schema version.  Bumped on grammar change.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Map a librarian/dispatcher trace to the manifest DTO.</summary>
    /// <param name="dispatcher">Engine label (eg "eevee", "cycles").</param>
    /// <param name="trace">Trace returned by <see cref="DispatcherAssetResolver.Resolve"/>.</param>
    public static AssetResolutionManifestDto FromTrace(string dispatcher, ResolutionTrace trace)
    {
        if (dispatcher is null) throw new System.ArgumentNullException(nameof(dispatcher));
        if (trace is null) throw new System.ArgumentNullException(nameof(trace));

        var entries = ImmutableArray.CreateBuilder<AssetResolutionTraceEntryDto>(trace.Entries.Length);
        foreach (var e in trace.Entries)
        {
            entries.Add(e switch
            {
                ResolutionTraceEntry.Resolved r => new AssetResolutionTraceEntryDto(
                    Verdict:         "Resolved",
                    SpecKind:        r.Spec.Kind.ToString(),
                    SpecBcp47:       r.Spec.Bcp47,
                    SpecName:        r.Spec.Name,
                    ResolvedAssetId: r.Candidate.AssetId.ToString(),
                    ResolvedName:    r.Candidate.Name,
                    ResolvedPath:    r.Candidate.RelativePath,
                    Score:           r.Score,
                    AscendDistance:  r.AscendDistance,
                    CreatedNewRow:   null,
                    Reason:          r.Reason),

                ResolutionTraceEntry.Generated g => new AssetResolutionTraceEntryDto(
                    Verdict:         "Generated",
                    SpecKind:        g.Spec.Kind.ToString(),
                    SpecBcp47:       g.Spec.Bcp47,
                    SpecName:        g.Spec.Name,
                    ResolvedAssetId: g.Candidate.AssetId.ToString(),
                    ResolvedName:    g.Candidate.Name,
                    ResolvedPath:    g.Candidate.RelativePath,
                    Score:           null,
                    AscendDistance:  null,
                    CreatedNewRow:   g.CreatedNewRow,
                    Reason:          g.Reason),

                ResolutionTraceEntry.Blocked b => new AssetResolutionTraceEntryDto(
                    Verdict:         "Blocked",
                    SpecKind:        b.Spec.Kind.ToString(),
                    SpecBcp47:       b.Spec.Bcp47,
                    SpecName:        b.Spec.Name,
                    ResolvedAssetId: null, ResolvedName: null, ResolvedPath: null,
                    Score:           null, AscendDistance: null, CreatedNewRow: null,
                    Reason:          b.Reason),

                ResolutionTraceEntry.FactoryRefused fr => new AssetResolutionTraceEntryDto(
                    Verdict:         "FactoryRefused",
                    SpecKind:        fr.Spec.Kind.ToString(),
                    SpecBcp47:       fr.Spec.Bcp47,
                    SpecName:        fr.Spec.Name,
                    ResolvedAssetId: null, ResolvedName: null, ResolvedPath: null,
                    Score:           null, AscendDistance: null, CreatedNewRow: null,
                    Reason:          fr.Reason),

                _ => throw new System.InvalidOperationException(
                    $"asset.dispatch: unknown ResolutionTraceEntry {e.GetType().Name}"),
            });
        }

        return new AssetResolutionManifestDto(
            SchemaVersion:       CurrentSchemaVersion,
            Dispatcher:          dispatcher,
            Entries:             entries.ToImmutable(),
            ResolvedCount:       trace.ResolvedCount,
            GeneratedCount:      trace.GeneratedCount,
            BlockedCount:        trace.BlockedCount,
            FactoryRefusedCount: trace.FactoryRefusedCount,
            AllOk:               trace.AllOk,
            BatchReason:         trace.Reason);
    }
}
