// Bharat Cinema OS · Tier 2.5 · BseInstrumentEntry.
//
// Per-instrument descriptor for the 6-tag locked bank declared in
// N7_LOCKED_PLAN_2026_05_24.md §N7.1 + AIM §17. Entry binds an
// InstrumentTag (from WaveguideInstrumentTag.Catalogue) to its
// physics class, kernel type name, fundamental Hz range, and
// implementation-status flag. Sealed primary-ctor only.

namespace SharedLibrary.Intelligence.Bse.V1.Bank;

public sealed record BseInstrumentEntry(
    string InstrumentTag,
    string PhysicsClass,
    string KernelTypeName,
    bool   NativeBridgeRequired,
    int    FundamentalHzMin,
    int    FundamentalHzMax,
    bool   IsImplemented)
{
    public const string SchemaTag = "cinema.bse.instrument-bank.entry.v1";

    public const string PhysicsPluckedString    = "plucked-string";
    public const string PhysicsDroneString      = "drone-string";
    public const string PhysicsBandedBar        = "banded-bar-membrane";
    public const string PhysicsWoodwindPipe     = "woodwind-pipe";
}
