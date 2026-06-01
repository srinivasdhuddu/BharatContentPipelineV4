// Bharat Cinema OS - Epic CTVE-5 - CinematicIntegrityScoreReceipt.
// Signed bundle that aggregates the four runtime CTVE guards
// plus the upstream emotional + environment declarations into
// 8 named integrity scalars. Each scalar in [0,1]; each must
// clear its floor for the bundle to PASS. Consumed by CTVE-6 /
// I4 demo gate. Ns cinema.ctve.score.

namespace SharedLibrary.Intelligence.Ctve.V1;

public sealed record CinematicIntegrityScoreReceipt(
    string Schema,
    string BeatId,
    double PerformanceIntegrity,
    double MotionIntegrity,
    double EnvironmentIntegrity,
    double EmotionalIntegrity,
    double CinematicIntegrity,
    double AcousticIntegrity,
    double NativityIntegrity,
    double RuntimeIntegrity,
    double Aggregate,
    double IntegrityFloor,
    string FailedAxis,
    bool Pass,
    string Reason,
    string PHashGuardHashBlake2b,
    string MotionGuardHashBlake2b,
    string LipsyncGuardHashBlake2b,
    string EnvironmentGuardHashBlake2b,
    string EnsTensorHashBlake2b,
    string MeiEnvironmentHashBlake2b,
    string ScoreHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ctve.score.v1";

    /// <summary>
    /// Default integrity floor applied to every scalar. A
    /// scalar below this floor fails the bundle. 0.5 enforces
    /// "more than half" on each named axis.
    /// </summary>
    public const double DefaultIntegrityFloor = 0.5;
}
