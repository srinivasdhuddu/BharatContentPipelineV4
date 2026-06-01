// Bharat Cinema OS - Epic I4 - signed ThirtySecondDemoReceipt.
// Carries the deterministic merkle of a multi-beat cinematic demo:
// per-beat (signed FrameBundleReceipt from I2) paired with its
// (signed CtveDemoAuthorisationReceipt from CTVE-6). Total runtime
// must meet or exceed the caller-supplied minimum duration
// (default 30s — the D10 demo bar).

namespace SharedLibrary.Intelligence.Rpr.V1;

public sealed record ThirtySecondDemoReceipt(
    string Schema,
    int BeatCount,
    int FramesPerSecond,
    int TotalFrames,
    double DurationSeconds,
    double RequiredSeconds,
    string BeatMerkleHashBlake2b,
    string Reason,
    string DemoHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.i4.demo.v1";

    /// <summary>D10 demo bar: at least 30 seconds of authored cinema.</summary>
    public const double DefaultRequiredSeconds = 30.0;

    /// <summary>EEVEE-Next default render rate matching the I1 script.</summary>
    public const int DefaultFramesPerSecond = 24;
}
