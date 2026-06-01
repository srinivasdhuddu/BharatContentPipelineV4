namespace SharedLibrary.Enums;

/// <summary>
/// Content niches for the BharatContentPipeline channels. Each value is
/// a universal niche slug — never name a value after a specific story,
/// character, or pilot. ABI: integer values are persisted and exposed
/// through public API contracts; renaming a symbol is allowed only if
/// the integer value is preserved.
/// </summary>
public enum Niche
{
    HinduPhilosophy        = 0,
    VedasAndUpanishads     = 1,
    IndianHistory          = 2,
    MoralStories           = 3,
    TechForBharat          = 4,
    // N18 Phase U Wave U.1 (2026-05-30): renamed from the prior
    // pilot-named symbol to remove a specific scripture from the
    // universal niche taxonomy. Integer value 5 preserved for ABI
    // compatibility. Operators producing long-form Hindu-scripture
    // content select this niche (universal slug) and pass the
    // specific scripture via the topic / IStoryRegistry id
    // (Phase U Wave U.2).
    HinduScriptureLongForm = 5,
    SocialInspiration      = 6,
    IndianCulture          = 7
}
