// Phase E - Reflective Cinema Cognition fixtures.
// Shared helpers mirroring the Phase C/D fixture sets.

using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Upc.V1;

namespace IntegrationTests.Cinema.Reflection;

internal static class PhaseEFixtures
{
    public static readonly BigInteger D = 2753;
    public static readonly BigInteger E = 17;
    public static readonly BigInteger N = 3233;
    public const string FixedUtcIso = "2026-05-04T12:00:00Z";

    public static readonly byte[] FrameBytes = Encoding.UTF8.GetBytes("phase-e-frame-fixture-bytes-2026-05-04");
    public static readonly byte[] TamperedFrameBytes = Encoding.UTF8.GetBytes("phase-e-frame-tampered-bytes-2026-05-04");

    public static CinemaOsRequest SignedRequest(string jobId = "job_e_reflect")
    {
        var draft = CinemaOsRequestSigner.Assemble(
            jobId,
            StoryCategory.T7KrishnaArjunaMythology,
            NativityLane.N13Sanskrit,
            OutputFormat.F6MythologicalRuntime,
            DimensionalStyle.Dim3DFull,
            seed: 42,
            utcIso: FixedUtcIso);
        return CinemaOsRequestSigner.Sign(draft, D, E, N);
    }

    public static EnsEmotionalTensor SignedTensor(
        string beatId = "beat_e1",
        double tension = 0.5, double divinity = 0.5, double grief = 0.5, double intimacy = 0.5,
        double awe = 0.5, double fear = 0.5, double hope = 0.5, double warPressure = 0.5)
    {
        var draft = EnsEmotionalTensorSigner.Assemble(beatId, tension, divinity, grief, intimacy, awe, fear, hope, warPressure);
        return EnsEmotionalTensorSigner.Sign(draft, D, E, N);
    }

    public static UpcPerformancePlanReceipt SignedPlan(EnsEmotionalTensor tensor)
    {
        var draft = UpcPerformancePlanSigner.Assemble(
            storyNodeId: "node_e1",
            nativityLane: "N13Sanskrit",
            embodimentId: "embodiment_krishna",
            tensor: tensor,
            rigCurvesHashBlake2b: new string('1', 64),
            cameraPathHashBlake2b: new string('2', 64),
            environmentHashBlake2b: new string('3', 64),
            bgmStemsHashBlake2b: new string('4', 64),
            vfxCuesHashBlake2b: new string('5', 64),
            lipsyncCurvesHashBlake2b: new string('6', 64));
        return UpcPerformancePlanSigner.Sign(draft, D, E, N);
    }
}
