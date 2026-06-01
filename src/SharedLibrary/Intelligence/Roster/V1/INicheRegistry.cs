// Bharat Cinema OS · N18 Phase U Wave U.4 — Universal Niche Registry seam.
//
// Per-`Niche` defaults seam. Each niche resolves to an opaque
// `NicheDefaults` record carrying the default story-axis tag (T*),
// nativity-axis tag (N*), format-axis tag (F*), expert-prompt
// context and hashtag set. Tenants may register an alternate signed
// impl to ship a non-default cinema-universe under any niche.
//
// Default DI binding: `BharatBootstrapNicheRegistry` (the canonical
// Bharat-Cinema-OS defaults, sourced from `NicheConstants`).
//
// N20 Wave N20.2 (2026-05-31) — additive evolution: universal
// Cinema OS must not be gated by a closed enum of Indian niches.
// Added a string-keyed registration path (`UniversalNicheDefaults`,
// `AllNicheKeys`, `TryGetByKey`, `ContainsKey`) alongside the
// existing enum-keyed methods. The enum-keyed methods are UNCHANGED
// (byte-identical for T7 / `BharatBootstrapNicheRegistry`).
// Default interface implementations bridge the two surfaces:
// enum-keyed niches surface under string key
// `"enum:" + niche.ToString()` automatically, so a single
// `BharatBootstrapNicheRegistry` is reachable by both APIs without
// editing its source. Tenants who need non-Hindu niches (e.g. the
// N20 `NoirUrbanNicheRegistry`) implement the string-keyed members
// directly with a domain-meaningful slug like `"noir-urban"`.
//
// Ns: cinema.roster.niche

using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.Roster.V1;

public sealed record NicheDefaults(
    Niche Niche,
    string NicheSlug,
    string DefaultStoryAxisTag,
    string DefaultNativityAxisTag,
    string DefaultFormatAxisTag,
    string ExpertPromptContext,
    IReadOnlyList<string> Hashtags);

/// <summary>
/// String-keyed sibling of <see cref="NicheDefaults"/> — opaque
/// niche key so tenants can declare niches the closed
/// <see cref="Niche"/> enum does not name (e.g. NoirUrban, ArcticSurvival).
/// </summary>
public sealed record UniversalNicheDefaults(
    string NicheKey,
    string DisplayName,
    string DefaultStoryAxisTag,
    string DefaultNativityAxisTag,
    string DefaultFormatAxisTag,
    string ExpertPromptContext,
    IReadOnlyList<string> Hashtags);

public interface INicheRegistry
{
    IReadOnlyList<Niche> AllNiches { get; }
    NicheDefaults? TryGet(Niche niche);
    bool Contains(Niche niche);

    // --- N20.2 additive string-keyed surface ------------------------
    // Default impls bridge from enum-keyed registries (T7
    // BharatBootstrapNicheRegistry) without editing their source:
    // every enum niche surfaces under key "enum:" + niche.ToString().
    // String-keyed tenants (T9 NoirUrbanNicheRegistry) override
    // these three members directly with their own slug vocabulary.

    /// <summary>String-keyed roster. Default impl surfaces every
    /// enum niche under the opaque key "enum:" + niche.ToString().</summary>
    IReadOnlyList<string> AllNicheKeys
        => AllNiches.Select(n => "enum:" + n.ToString()).ToArray();

    /// <summary>String-keyed lookup. Default impl recognises the
    /// "enum:" prefix and delegates to the enum-keyed surface.</summary>
    UniversalNicheDefaults? TryGetByKey(string nicheKey)
    {
        if (string.IsNullOrEmpty(nicheKey)) return null;
        if (!nicheKey.StartsWith("enum:", StringComparison.Ordinal)) return null;
        var enumName = nicheKey.Substring("enum:".Length);
        if (!Enum.TryParse<Niche>(enumName, out var n)) return null;
        var d = TryGet(n);
        if (d is null) return null;
        return new UniversalNicheDefaults(
            NicheKey: nicheKey,
            DisplayName: d.NicheSlug,
            DefaultStoryAxisTag: d.DefaultStoryAxisTag,
            DefaultNativityAxisTag: d.DefaultNativityAxisTag,
            DefaultFormatAxisTag: d.DefaultFormatAxisTag,
            ExpertPromptContext: d.ExpertPromptContext,
            Hashtags: d.Hashtags);
    }

    /// <summary>String-keyed contains check. Default impl delegates
    /// to <see cref="TryGetByKey"/>.</summary>
    bool ContainsKey(string nicheKey) => TryGetByKey(nicheKey) is not null;
}

/// <summary>
/// Honest no-data default. Returns null for every niche so consumers
/// must register a real impl before relying on per-niche defaults.
/// </summary>
public sealed class NullNicheRegistry : INicheRegistry
{
    public IReadOnlyList<Niche> AllNiches => Array.Empty<Niche>();
    public NicheDefaults? TryGet(Niche niche) => null;
    public bool Contains(Niche niche) => false;

    // N20.2: explicit string-keyed surface so the null registry
    // returns nothing on BOTH APIs (defensive — no fall-through
    // into the default interface impl).
    public IReadOnlyList<string> AllNicheKeys => Array.Empty<string>();
    public UniversalNicheDefaults? TryGetByKey(string nicheKey) => null;
    public bool ContainsKey(string nicheKey) => false;
}

