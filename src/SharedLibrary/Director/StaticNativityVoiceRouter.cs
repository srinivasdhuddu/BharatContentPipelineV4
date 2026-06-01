// BCOS-D3 — Default static implementation of INativityVoiceRouter.
//
// Pure, deterministic, refuses on no-match. No DI, no IO, no clock. Suitable
// as the only router used by tests + fixtures + the BharatCinemaOSDirector
// PlanCompiler (D5). A wired-up router that consults VoiceProviderRegistry
// is intentionally NOT here — that landing is gated by the brother trigger.
//
// Match rules (in order — first hit wins):
//   1. Exact match: catalog entry with role == request.Role AND
//      languageTag == request.PreferredLanguageTag.
//   2. Lane fallback: walk request.CulturalLanes.Lanes from most-specific to
//      least-specific; for each lane, find an entry whose languageTag is a
//      prefix-match (e.g. lane "te-IN-classical" matches catalog "te-IN")
//      AND role matches.
//   3. Role-only fallback: an exact role match, language tag ignored — but
//      only if request.PreferredLanguageTag is empty / "any".
//   4. Refusal: return Reason
//      "VL.cog.dir.voice.router:no-match-for-role=<role>,lang=<lang>,lanes=<csv>".
//
// Determinism: catalog order is the tiebreaker. No scoring, no randomness.

namespace SharedLibrary.Director;

public sealed class StaticNativityVoiceRouter : INativityVoiceRouter
{
    private const string Ns = "VL.cog.dir.voice.router";

    public VoicePickResult Resolve(VoicePickRequest request, IReadOnlyList<VoiceCatalogEntry> catalog)
    {
        if (catalog.Count == 0)
            return Refuse(request, "empty-catalog");

        // Rule 1 — exact role + language match.
        for (var i = 0; i < catalog.Count; i++)
        {
            var e = catalog[i];
            if (e.Role == request.Role
                && string.Equals(e.LanguageTag, request.PreferredLanguageTag, StringComparison.Ordinal))
            {
                return Pick(e, $"{Ns}:exact role+lang");
            }
        }

        // Rule 2 — lane fallback.
        for (var li = 0; li < request.CulturalLanes.Lanes.Count; li++)
        {
            var lane = request.CulturalLanes.Lanes[li];
            for (var i = 0; i < catalog.Count; i++)
            {
                var e = catalog[i];
                if (e.Role != request.Role) continue;
                if (LanePrefixMatches(lane, e.LanguageTag))
                    return Pick(e, $"{Ns}:lane-fallback lane={lane}");
            }
        }

        // Rule 3 — role-only fallback when caller did not pin a language.
        if (string.IsNullOrEmpty(request.PreferredLanguageTag)
            || string.Equals(request.PreferredLanguageTag, "any", StringComparison.OrdinalIgnoreCase))
        {
            for (var i = 0; i < catalog.Count; i++)
            {
                var e = catalog[i];
                if (e.Role == request.Role)
                    return Pick(e, $"{Ns}:role-only");
            }
        }

        return Refuse(request, BuildNoMatchAxis(request));
    }

    private static bool LanePrefixMatches(string lane, string catalogLang)
    {
        // Lane "te-IN-classical" should match catalog "te-IN" and catalog "te".
        if (string.Equals(lane, catalogLang, StringComparison.Ordinal)) return true;
        if (lane.StartsWith(catalogLang + "-", StringComparison.Ordinal)) return true;
        // Conversely catalog "te-IN" should match a coarser lane "te".
        if (catalogLang.StartsWith(lane + "-", StringComparison.Ordinal)) return true;
        return false;
    }

    private static VoicePickResult Pick(VoiceCatalogEntry e, string reason) =>
        new(Ok: true,
            Pick: new VoicePick(e.ProviderId, e.VoiceId, e.LanguageTag, e.DisplayLabel, reason),
            Reason: null);

    private static VoicePickResult Refuse(VoicePickRequest req, string axis) =>
        new(Ok: false, Pick: null, Reason: $"{Ns}:{axis}");

    private static string BuildNoMatchAxis(VoicePickRequest req)
    {
        var lanes = string.Join(",", req.CulturalLanes.Lanes);
        return $"no-match-for-role={(int)req.Role},lang={req.PreferredLanguageTag},lanes={lanes}";
    }
}
