// Bharat Cinema OS · Tier 6.3 / Stream 09 — VFX Symbolic Lexicon (additive
// to existing 4-axis Rvi/V1/RviVfxReceipt). Closed enum of symbolic VFX
// codes triggered per (NativityLane, EnsEmotionalTensor axis). Pure-data
// closed list — extension is Law-15 additive (append-only).

namespace SharedLibrary.Intelligence.Rvi.V1.Symbolic;

public enum VfxSymbolCode
{
    DivineHalo = 1,
    SacredFlame = 2,
    WrathStorm = 3,
}

public static class VfxSymbolCodeExtensions
{
    public const int ExpectedCount = 3;

    public static string Tag(this VfxSymbolCode c) => c switch
    {
        VfxSymbolCode.DivineHalo  => "divine-halo",
        VfxSymbolCode.SacredFlame => "sacred-flame",
        VfxSymbolCode.WrathStorm  => "wrath-storm",
        _ => throw new System.InvalidOperationException("cinema.rvi.symbolic|unknown-symbol-code:" + (int)c),
    };
}
