// Bharat Cinema OS - Epic CTVE-5 - CinematicIntegrityScorer.
// Binding output of the CTVE layer. Consumes the four signed
// CTVE guard receipts (CTVE-1..CTVE-4) plus the signed ENS
// emotional tensor and signed MEI environment receipt for the
// same beat, and emits 8 named integrity scalars each in
// [0,1]. Each scalar must clear its floor for the bundle to
// PASS. The signed bundle is consumed by CTVE-6 / I4 demo gate
// (no mp4 unless this receipt verifies AND Pass==true).
//
// Vow 8 scope:
//   - Performance  <- CTVE-1 PHashGuard         (frame-bytes authenticity)
//   - Motion       <- CTVE-2 MotionLiveness     (mean pair energy)
//   - Environment  <- CTVE-4 EnvReact           (luminance range vs declared)
//   - Acoustic     <- CTVE-3 LipsyncTruth       (1 - desync/tolerance)
//   - Emotional    <- ENS tensor                (axis mean clamped)
//   - Nativity     <- MEI declared lane tags    (binary; transparently weak)
//   - Cinematic    <- arithmetic mean of Performance, Motion,
//                     Environment, Acoustic
//   - Runtime      <- all 4 guards Pass         (binary)
// Each axis is a transparent deterministic function of one
// upstream signed value; the bundle does not invent metrics.
//
// All six inputs must be signed AND share the same BeatId.
// Ns cinema.ctve.score.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ctve.V1;

public static class CinematicIntegrityScorer
{
    public const string Ns = "cinema.ctve.score";

    public static CinematicIntegrityScoreReceipt Score(
        string beatId,
        PHashGuardReceipt phash,
        MotionLivenessReceipt motion,
        LipsyncTruthReceipt lipsync,
        EnvironmentReactivityReceipt environment,
        EnsEmotionalTensor ens,
        MeiEnvironmentReceipt mei,
        double integrityFloor = CinematicIntegrityScoreReceipt.DefaultIntegrityFloor)
    {
        if (string.IsNullOrWhiteSpace(beatId))
            throw new InvalidOperationException(Reason("beat-id-empty"));
        ArgumentNullException.ThrowIfNull(phash);
        ArgumentNullException.ThrowIfNull(motion);
        ArgumentNullException.ThrowIfNull(lipsync);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(ens);
        ArgumentNullException.ThrowIfNull(mei);
        if (integrityFloor < 0.0 || integrityFloor > 1.0)
            throw new InvalidOperationException(Reason("integrity-floor-out-of-range|floor=" + integrityFloor.ToString("F6", CultureInfo.InvariantCulture)));

        AssertSigned("phash", phash.GuardHashBlake2b, phash.SignatureHex);
        AssertSigned("motion", motion.GuardHashBlake2b, motion.SignatureHex);
        AssertSigned("lipsync", lipsync.GuardHashBlake2b, lipsync.SignatureHex);
        AssertSigned("environment", environment.GuardHashBlake2b, environment.SignatureHex);
        AssertSigned("ens", ens.TensorHashBlake2b, ens.SignatureHex);
        AssertSigned("mei", mei.EnvironmentHashBlake2b, mei.SignatureHex);

        AssertBeat("phash", phash.BeatId, beatId);
        AssertBeat("motion", motion.BeatId, beatId);
        AssertBeat("lipsync", lipsync.BeatId, beatId);
        AssertBeat("environment", environment.BeatId, beatId);
        AssertBeat("ens", ens.BeatId, beatId);
        AssertBeat("mei", mei.BeatId, beatId);

        // -- Scalars ----------------------------------------------------------

        // Performance: PHash min-distance / threshold. min-distance > threshold
        // already passes the guard; clamp to [0,1].
        double phashScalar = Clamp01(
            phash.MinObservedDistance / Math.Max(1.0, phash.RejectionThreshold));

        // Motion: mean pair energy already in [0,1].
        double motionScalar = Clamp01(motion.MeanPairEnergy);

        // Acoustic: 1 - desync/tolerance. desync==0 -> 1.0. desync>=tolerance -> 0.0.
        double acousticScalar = Clamp01(1.0 - (lipsync.MaxDesyncMs / Math.Max(1e-9, lipsync.ToleranceMs)));

        // Environment: trivial-below-floor pass -> 1.0; else luminance range vs required.
        double envScalar;
        if (environment.DeclaredLightDensity < environment.DeclarationFloor)
        {
            envScalar = 1.0;
        }
        else
        {
            double required = Math.Max(1e-9, environment.RequiredLuminanceRange);
            envScalar = Clamp01(environment.LuminanceRange / required);
        }

        // Emotional: mean of 8 ENS axes (each already clamped [0,1]).
        double emotionalScalar = Clamp01((
            ens.Tension + ens.Divinity + ens.Grief + ens.Intimacy +
            ens.Awe + ens.Fear + ens.Hope + ens.WarPressure) / 8.0);

        // Nativity: binary - both story + nativity tags non-empty.
        double nativityScalar =
            !string.IsNullOrWhiteSpace(mei.StoryAxisTag) &&
            !string.IsNullOrWhiteSpace(mei.NativityAxisTag) ? 1.0 : 0.0;

        // Cinematic: mean of the 4 CTVE-derived scalars.
        double cinematicScalar = (phashScalar + motionScalar + envScalar + acousticScalar) / 4.0;

        // Runtime: all 4 guards must Pass.
        double runtimeScalar =
            phash.Pass && motion.Pass && lipsync.Pass && environment.Pass ? 1.0 : 0.0;

        // Aggregate: arithmetic mean of all 8 scalars.
        double aggregate = (phashScalar + motionScalar + envScalar + emotionalScalar
                          + cinematicScalar + acousticScalar + nativityScalar + runtimeScalar) / 8.0;

        // -- Floor check ------------------------------------------------------

        string failedAxis = "";
        if (phashScalar     < integrityFloor) failedAxis = "Performance";
        else if (motionScalar    < integrityFloor) failedAxis = "Motion";
        else if (envScalar       < integrityFloor) failedAxis = "Environment";
        else if (emotionalScalar < integrityFloor) failedAxis = "Emotional";
        else if (cinematicScalar < integrityFloor) failedAxis = "Cinematic";
        else if (acousticScalar  < integrityFloor) failedAxis = "Acoustic";
        else if (nativityScalar  < integrityFloor) failedAxis = "Nativity";
        else if (runtimeScalar   < integrityFloor) failedAxis = "Runtime";

        bool pass = failedAxis.Length == 0;
        string reason = pass
            ? Reason($"pass|aggregate={aggregate.ToString("F6", CultureInfo.InvariantCulture)}|floor={integrityFloor.ToString("F6", CultureInfo.InvariantCulture)}")
            : Reason($"reject|axis={failedAxis}|aggregate={aggregate.ToString("F6", CultureInfo.InvariantCulture)}|floor={integrityFloor.ToString("F6", CultureInfo.InvariantCulture)}");

        return new CinematicIntegrityScoreReceipt(
            Schema: CinematicIntegrityScoreReceipt.SchemaTag,
            BeatId: beatId,
            PerformanceIntegrity: phashScalar,
            MotionIntegrity: motionScalar,
            EnvironmentIntegrity: envScalar,
            EmotionalIntegrity: emotionalScalar,
            CinematicIntegrity: cinematicScalar,
            AcousticIntegrity: acousticScalar,
            NativityIntegrity: nativityScalar,
            RuntimeIntegrity: runtimeScalar,
            Aggregate: aggregate,
            IntegrityFloor: integrityFloor,
            FailedAxis: failedAxis,
            Pass: pass,
            Reason: reason,
            PHashGuardHashBlake2b: phash.GuardHashBlake2b,
            MotionGuardHashBlake2b: motion.GuardHashBlake2b,
            LipsyncGuardHashBlake2b: lipsync.GuardHashBlake2b,
            EnvironmentGuardHashBlake2b: environment.GuardHashBlake2b,
            EnsTensorHashBlake2b: ens.TensorHashBlake2b,
            MeiEnvironmentHashBlake2b: mei.EnvironmentHashBlake2b,
            ScoreHashBlake2b: "",
            SignatureHex: "");
    }

    public static CinematicIntegrityScoreReceipt Sign(CinematicIntegrityScoreReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ScoreHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CinematicIntegrityScoreReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ScoreHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ScoreHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static byte[] CanonicalJson(CinematicIntegrityScoreReceipt r)
    {
        var stripped = r with { ScoreHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    private static void AssertSigned(string label, string hash, string sig)
    {
        if (string.IsNullOrEmpty(hash) || string.IsNullOrEmpty(sig))
            throw new InvalidOperationException(Reason(label + "-unsigned"));
    }

    private static void AssertBeat(string label, string actual, string expected)
    {
        if (!string.Equals(actual, expected, StringComparison.Ordinal))
            throw new InvalidOperationException(
                Reason($"beat-mismatch|input={label}|expected={expected}|got={actual}"));
    }

    private static double Clamp01(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
