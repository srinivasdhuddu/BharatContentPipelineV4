// Bharat Cinema OS - Phase E7.1 - Telemetry Observation kernel.
//
// A telemetry observation is a post-render signed claim about
// a RenderArtifact: did it ship, how big, how long to encode,
// what engagement score predicted vs observed.
//
// Observations are *not* a new PCDU kind - they piggy-back on
// CritiqueReport (kind 8) with a dedicated payload schema:
//   rcos.telemetry.observation.v1
//
// Pure-static. Deterministic for identical (artifact, payload)
// pairs. Reason-trace Ns = "rcos.telemetry".

namespace SharedLibrary.Intelligence.Telemetry.V1;

using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using SharedLibrary.Intelligence.Pcdu.V1;

public sealed record TelemetryObservation(
    string ArtifactNodeId,
    string FormatTag,
    long   ByteLength,
    int    EncodeMillis,
    double PredictedEngagementScore,
    double ObservedEngagementScore)
{
    public const string Ns = "rcos.telemetry.observation";
    public const string Schema = "rcos.telemetry.observation.v1";

    public string ToCanonicalJson()
    {
        var inv = CultureInfo.InvariantCulture;
        return "{"
            + "\"schema\":\"" + Schema + "\","
            + "\"artifactNodeId\":\"" + ArtifactNodeId + "\","
            + "\"formatTag\":\"" + FormatTag + "\","
            + "\"byteLength\":" + ByteLength.ToString(inv) + ","
            + "\"encodeMillis\":" + EncodeMillis.ToString(inv) + ","
            + "\"predictedEngagementScore\":" + PredictedEngagementScore.ToString("R", inv) + ","
            + "\"observedEngagementScore\":"  + ObservedEngagementScore.ToString("R",  inv)
            + "}";
    }
}

public static class TelemetryObservationKernel
{
    public const string Ns = "rcos.telemetry";

    public static PcduNode Mint(
        TelemetryObservation obs,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        var parents = ImmutableArray.Create(obs.ArtifactNodeId);
        var reasonTail =
            "telemetry|format=" + obs.FormatTag
            + "|bytes="    + obs.ByteLength.ToString(CultureInfo.InvariantCulture)
            + "|ms="       + obs.EncodeMillis.ToString(CultureInfo.InvariantCulture)
            + "|predict="  + obs.PredictedEngagementScore.ToString("R", CultureInfo.InvariantCulture)
            + "|observe="  + obs.ObservedEngagementScore.ToString("R",  CultureInfo.InvariantCulture);
        return PcduSigner.Mint(
            kind: PcduKind.CritiqueReport,
            parentIds: parents,
            payloadCanonical: obs.ToCanonicalJson(),
            reasonTail: reasonTail,
            d: d, eExp: eExp, n: n);
    }
}
