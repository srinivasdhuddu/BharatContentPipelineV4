// Bharat Cinema OS - Epic CTVE-6 - CtveDemoAuthorisationReceipt.
// Signed proof that all five CTVE signatures verified AND
// every guard Pass flag is true AND the bundle Pass flag is
// true. I4 EEVEE-Next runner must obtain this receipt before
// invoking ffmpeg mp4 assembly. No mp4 may exist without a
// verifying authorisation. Ns cinema.ctve.gate.

namespace SharedLibrary.Intelligence.Ctve.V1;

public sealed record CtveDemoAuthorisationReceipt(
    string Schema,
    string BeatId,
    string PHashGuardHashBlake2b,
    string MotionGuardHashBlake2b,
    string LipsyncGuardHashBlake2b,
    string EnvironmentGuardHashBlake2b,
    string ScoreHashBlake2b,
    double Aggregate,
    double IntegrityFloor,
    string Reason,
    string AuthorisationHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ctve.gate.v1";
}
