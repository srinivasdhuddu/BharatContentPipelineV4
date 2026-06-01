// Bharat Cinema OS · N1 sub-step N1.1 · Render tier constants.
//
// Strings (not enum) for canonical-JSON friendliness and to match
// the receipt-string convention used across Cinema OS signed records.
// T720 is the default lane — NO permission token required.
// T1080 / T2K / T4K require a signed RenderTierPermission scoped to
// exactly one FilmId, unlocked by the brother's exact trigger phrase.

namespace SharedLibrary.Intelligence.Render.V1.Tier;

public static class RenderTier
{
    public const string T720  = "T720";
    public const string T1080 = "T1080";
    public const string T2K   = "T2K";
    public const string T4K   = "T4K";
    // N2 (RARG) additive extension — Law 15 (extend, never delete).
    public const string T8K   = "T8K";

    /// <summary>True iff the tier requires a signed permission token.</summary>
    public static bool RequiresPermission(string tier) =>
        tier == T1080 || tier == T2K || tier == T4K || tier == T8K;

    /// <summary>True iff the supplied string is a known tier.</summary>
    public static bool IsKnown(string tier) =>
        tier == T720 || tier == T1080 || tier == T2K || tier == T4K || tier == T8K;
}
