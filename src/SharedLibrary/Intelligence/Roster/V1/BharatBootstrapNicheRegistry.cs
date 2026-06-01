// Bharat Cinema OS · N18 Phase U Wave U.4 — Bootstrap NicheRegistry impl.
//
// Canonical Bharat-Cinema-OS niche defaults. Sources the per-niche
// expert-prompt context and hashtags from `NicheConstants` and
// supplies a universal default story-axis (T0-generic), nativity-axis
// (N1-telugu — the L6 launch default), and format-axis
// (F1-full-3d-runtime-cinema) per niche.
//
// Tenants who want non-default per-niche behaviour register their
// own signed `INicheRegistry` AFTER `AddBharatRosterSeams()` —
// last-registration-wins per scope.
//
// Ns: cinema.roster.niche.bootstrap

using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Constants;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.Roster.V1;

public sealed class BharatBootstrapNicheRegistry : INicheRegistry
{
    private const string DefaultStoryAxisTag = "T0-universal-default";
    private const string DefaultNativityAxisTag = "N1-telugu";
    private const string DefaultFormatAxisTag = "F1-full-3d-runtime-cinema";

    private readonly IReadOnlyDictionary<Niche, NicheDefaults> _defaults;

    public BharatBootstrapNicheRegistry()
    {
        var map = new Dictionary<Niche, NicheDefaults>();
        foreach (Niche n in Enum.GetValues<Niche>())
        {
            var expert = NicheConstants.NicheExpertContext.TryGetValue(n, out var ctx)
                ? ctx
                : string.Empty;
            var tags = NicheConstants.NicheHashtags.TryGetValue(n, out var hs)
                ? (IReadOnlyList<string>)hs
                : Array.Empty<string>();
            map[n] = new NicheDefaults(
                Niche: n,
                NicheSlug: n.ToString(),
                DefaultStoryAxisTag: DefaultStoryAxisTag,
                DefaultNativityAxisTag: DefaultNativityAxisTag,
                DefaultFormatAxisTag: DefaultFormatAxisTag,
                ExpertPromptContext: expert,
                Hashtags: tags);
        }
        _defaults = map;
        AllNiches = map.Keys.OrderBy(k => (int)k).ToArray();
    }

    public IReadOnlyList<Niche> AllNiches { get; }

    public NicheDefaults? TryGet(Niche niche)
        => _defaults.TryGetValue(niche, out var d) ? d : null;

    public bool Contains(Niche niche) => _defaults.ContainsKey(niche);
}
