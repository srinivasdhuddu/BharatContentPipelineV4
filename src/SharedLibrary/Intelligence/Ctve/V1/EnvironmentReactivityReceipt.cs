// Bharat Cinema OS - Epic CTVE-4 - EnvironmentReactivityReceipt.
// Signed verdict from EnvironmentReactivityGuard. Records the
// declared environment shift (from a signed MEI receipt) versus
// the luminance range actually observed across the frame
// sequence. Ns cinema.ctve.env.

namespace SharedLibrary.Intelligence.Ctve.V1;

public sealed record EnvironmentReactivityReceipt(
    string Schema,
    string BeatId,
    int FrameCount,
    double DeclaredLightDensity,
    double DeclarationFloor,
    double Sensitivity,
    double MinFrameLuminance,
    double MaxFrameLuminance,
    double LuminanceRange,
    double RequiredLuminanceRange,
    bool Pass,
    string Reason,
    string FrameBytesMerkleHashBlake2b,
    string MeiEnvironmentHashBlake2b,
    string GuardHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ctve.env.v1";

    /// <summary>
    /// Below this declared LightDensity the environment is
    /// considered static-by-design and the guard PASSES
    /// trivially (nothing to enforce). Above this floor the
    /// guard requires observed luminance range >= declared *
    /// Sensitivity.
    /// </summary>
    public const double DefaultDeclarationFloor = 0.05;

    /// <summary>
    /// Fraction of the declared LightDensity that must show up
    /// as observed luminance range. 0.05 = a declared shift of
    /// 1.0 must produce at least 0.05 of normalised luminance
    /// range across the sequence; weak enough to not reject
    /// genuine but subtle environment beats, strong enough to
    /// catch a flat-environment substitution under a declared
    /// shift (CTVE DoD #6 negative path).
    /// </summary>
    public const double DefaultSensitivity = 0.05;
}
