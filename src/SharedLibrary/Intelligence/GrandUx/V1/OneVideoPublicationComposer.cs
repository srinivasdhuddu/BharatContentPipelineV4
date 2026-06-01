// Bharat Cinema OS - Phase Grand UX - OneVideoPublicationComposer.
//
// Pure-static. Composes the three signed upstream verdicts
// (L6 launch, L-WIT witness, UAT acceptance) into a single
// signed OneVideoPublicationBundle ready for deploy.
//
// Two surfaces:
//
//   1) Compose(launch, witness, uat, d, e, n)
//      - pure kernel. Verifies all three upstream signatures,
//        pins the locked launch cell on each, cross-binds the
//        hash chain (witness.LaunchHash == launch.LaunchHash;
//        uat.LaunchHash == launch.LaunchHash;
//        uat.WitnessHash == witness.WitnessHash;
//        uat.Mp4Hash/WavHash/BindingHash == witness.*;
//        uat.WitnessMode == witness.WitnessMode), mirrors all
//        three honesty axes onto the bundle, and signs it.
//        No I/O. Vow 8: charter-stub bundles ARE composable
//        and signed - the bundle's WitnessMode mirror carries
//        the truth; the deploy gate refuses non-real-engine.
//
//   2) RequireDeployReady(bundle) - production gate. Deploy
//      MUST call this on every OneVideoPublicationBundle
//      before treating it as deploy-ready. Independently
//      re-checks the SIGNED bundle for:
//        * Bundle signature verifies.
//        * WitnessMode mirror == "real-engine"
//        * AcceptorId         == "brother"
//        * Decision           == "accepted"
//      Throws OneVideoPublicationFailedException otherwise.
//      Charter never calls this gate.
//
// Reason-trace Ns = "cinema.grandux.onevideo".

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Launch.V1;
using SharedLibrary.Intelligence.Uat.V1;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Intelligence.Witness.V1;

namespace SharedLibrary.Intelligence.GrandUx.V1;

public sealed class OneVideoPublicationFailedException : Exception
{
    public string Stage { get; }
    public OneVideoPublicationFailedException(string stage, string reason)
        : base(reason)
    {
        Stage = stage;
    }
}

public static class OneVideoPublicationComposer
{
    public const string Ns = "cinema.grandux.onevideo";

    /// <summary>
    /// Pure kernel. Verifies all three upstream signatures,
    /// pins the locked launch cell, cross-binds the hash chain,
    /// mirrors the honesty axes, and signs the bundle. Charter
    /// coverage signs both real-engine and charter-stub
    /// bundles; the deploy gate is the separate
    /// RequireDeployReady primitive.
    /// </summary>
    public static OneVideoPublicationBundle Compose(
        OneVideoLaunchReceipt launch,
        OneVideoWitnessReceipt witness,
        OneVideoUatReceipt uat,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(launch);
        ArgumentNullException.ThrowIfNull(witness);
        ArgumentNullException.ThrowIfNull(uat);

        // (1) Upstream signatures.
        if (string.IsNullOrEmpty(launch.LaunchHashBlake2b) || string.IsNullOrEmpty(launch.SignatureHex)
            || !OneVideoLaunchGate.Verify(launch, eExp, n))
            throw new OneVideoPublicationFailedException(
                OneVideoPublicationBundle.StageLaunchSignature,
                Reason("launch-signature-invalid"));
        if (string.IsNullOrEmpty(witness.WitnessHashBlake2b) || string.IsNullOrEmpty(witness.SignatureHex)
            || !OneVideoWitness.Verify(witness, eExp, n))
            throw new OneVideoPublicationFailedException(
                OneVideoPublicationBundle.StageWitnessSignature,
                Reason("witness-signature-invalid"));
        if (string.IsNullOrEmpty(uat.UatHashBlake2b) || string.IsNullOrEmpty(uat.SignatureHex)
            || !OneVideoUatRecorder.Verify(uat, eExp, n))
            throw new OneVideoPublicationFailedException(
                OneVideoPublicationBundle.StageUatSignature,
                Reason("uat-signature-invalid"));

        // (2) L6 must have passed.
        if (!launch.Pass)
            throw new OneVideoPublicationFailedException(
                OneVideoPublicationBundle.StageLaunchPass,
                Reason($"launch-not-passed|failedStage={launch.FailedStage}"));

        // (3) Locked launch cell pin. N18 Phase U Wave U.2: story
        // axis is now operator-supplied (no const). Cross-bind
        // witness + uat story tags against the launch story tag
        // directly. Nativity + format still pinned against bundle
        // consts (U.4 / U.5 drain them).
        AssertAxis(OneVideoPublicationBundle.StageStoryAxis, "witness-story",
            witness.StoryAxisTag, launch.StoryAxisTag);
        AssertAxis(OneVideoPublicationBundle.StageStoryAxis, "uat-story",
            uat.StoryAxisTag, launch.StoryAxisTag);
        AssertAxis(OneVideoPublicationBundle.StageNativityAxis, "launch-nativity",
            launch.NativityAxisTag, OneVideoPublicationBundle.PublicationNativityAxisTag);
        AssertAxis(OneVideoPublicationBundle.StageNativityAxis, "witness-nativity",
            witness.NativityAxisTag, OneVideoPublicationBundle.PublicationNativityAxisTag);
        AssertAxis(OneVideoPublicationBundle.StageNativityAxis, "uat-nativity",
            uat.NativityAxisTag, OneVideoPublicationBundle.PublicationNativityAxisTag);
        AssertAxis(OneVideoPublicationBundle.StageFormatAxis, "launch-format",
            launch.FormatAxisTag, OneVideoPublicationBundle.PublicationFormatAxisTag);
        AssertAxis(OneVideoPublicationBundle.StageFormatAxis, "witness-format",
            witness.FormatAxisTag, OneVideoPublicationBundle.PublicationFormatAxisTag);
        AssertAxis(OneVideoPublicationBundle.StageFormatAxis, "uat-format",
            uat.FormatAxisTag, OneVideoPublicationBundle.PublicationFormatAxisTag);

        // (4) Cross-bind launch <- witness, launch <- uat.
        if (!string.Equals(witness.LaunchHashBlake2b, launch.LaunchHashBlake2b, StringComparison.Ordinal))
            throw new OneVideoPublicationFailedException(
                OneVideoPublicationBundle.StageLaunchBinding,
                Reason($"witness-launch-hash-mismatch|launch={launch.LaunchHashBlake2b}|witness={witness.LaunchHashBlake2b}"));
        if (!string.Equals(uat.LaunchHashBlake2b, launch.LaunchHashBlake2b, StringComparison.Ordinal))
            throw new OneVideoPublicationFailedException(
                OneVideoPublicationBundle.StageLaunchBinding,
                Reason($"uat-launch-hash-mismatch|launch={launch.LaunchHashBlake2b}|uat={uat.LaunchHashBlake2b}"));

        // (5) Cross-bind witness <- uat.
        if (!string.Equals(uat.WitnessHashBlake2b, witness.WitnessHashBlake2b, StringComparison.Ordinal))
            throw new OneVideoPublicationFailedException(
                OneVideoPublicationBundle.StageWitnessBinding,
                Reason($"uat-witness-hash-mismatch|witness={witness.WitnessHashBlake2b}|uat={uat.WitnessHashBlake2b}"));

        // (6) Media binding (mp4 + wav + binding) - witness <- uat.
        if (!string.Equals(uat.Mp4HashBlake2b, witness.Mp4HashBlake2b, StringComparison.Ordinal))
            throw new OneVideoPublicationFailedException(
                OneVideoPublicationBundle.StageMp4Binding,
                Reason($"uat-mp4-hash-mismatch|witness={witness.Mp4HashBlake2b}|uat={uat.Mp4HashBlake2b}"));
        if (!string.Equals(uat.WavHashBlake2b, witness.WavHashBlake2b, StringComparison.Ordinal))
            throw new OneVideoPublicationFailedException(
                OneVideoPublicationBundle.StageWavBinding,
                Reason($"uat-wav-hash-mismatch|witness={witness.WavHashBlake2b}|uat={uat.WavHashBlake2b}"));
        if (!string.Equals(uat.BindingHashBlake2b, witness.BindingHashBlake2b, StringComparison.Ordinal))
            throw new OneVideoPublicationFailedException(
                OneVideoPublicationBundle.StageMediaBinding,
                Reason($"uat-binding-hash-mismatch|witness={witness.BindingHashBlake2b}|uat={uat.BindingHashBlake2b}"));

        // (7) Honesty axis: WitnessMode mirror must agree.
        if (!string.Equals(uat.WitnessMode, witness.WitnessMode, StringComparison.Ordinal))
            throw new OneVideoPublicationFailedException(
                OneVideoPublicationBundle.StageWitnessModeBinding,
                Reason($"uat-witness-mode-mismatch|witness={witness.WitnessMode}|uat={uat.WitnessMode}"));

        var draft = new OneVideoPublicationBundle(
            Schema: OneVideoPublicationBundle.SchemaTag,
            StoryAxisTag: launch.StoryAxisTag,
            NativityAxisTag: OneVideoPublicationBundle.PublicationNativityAxisTag,
            FormatAxisTag: OneVideoPublicationBundle.PublicationFormatAxisTag,
            AcceptorId: uat.AcceptorId,
            Decision: uat.Decision,
            WitnessMode: witness.WitnessMode,
            LeadBeatId: launch.LeadBeatId,
            BeatCount: launch.BeatCount,
            DurationSeconds: launch.DurationSeconds,
            RequiredSeconds: launch.RequiredSeconds,
            Mp4Path: witness.Mp4Path,
            Mp4SizeBytes: witness.Mp4SizeBytes,
            Mp4HashBlake2b: witness.Mp4HashBlake2b,
            WavPath: witness.WavPath,
            WavSizeBytes: witness.WavSizeBytes,
            WavHashBlake2b: witness.WavHashBlake2b,
            BindingHashBlake2b: witness.BindingHashBlake2b,
            LaunchHashBlake2b: launch.LaunchHashBlake2b,
            WitnessHashBlake2b: witness.WitnessHashBlake2b,
            UatHashBlake2b: uat.UatHashBlake2b,
            Reason: Reason($"composed|acceptor={uat.AcceptorId}|decision={uat.Decision}|witnessMode={witness.WitnessMode}"),
            BundleHashBlake2b: "",
            SignatureHex: "");

        return Sign(draft, d, eExp, n);
    }

    /// <summary>
    /// Production gate. Deploy MUST call this on every signed
    /// OneVideoPublicationBundle before treating it as
    /// deploy-ready. Requires the bundle signature verifies AND
    /// the WitnessMode mirror is real-engine AND AcceptorId is
    /// brother AND Decision is accepted. Charter never calls it.
    /// </summary>
    public static void RequireDeployReady(
        OneVideoPublicationBundle bundle, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(bundle);

        if (!Verify(bundle, eExp, n))
            throw new OneVideoPublicationFailedException(
                OneVideoPublicationBundle.StageBundleSignature,
                Reason("bundle-signature-invalid"));

        if (!string.Equals(bundle.WitnessMode, OneVideoWitnessReceipt.WitnessModeRealEngine, StringComparison.Ordinal))
            throw new OneVideoPublicationFailedException(
                OneVideoPublicationBundle.StageWitnessMode,
                Reason($"witness-mode-not-real-engine|mode={bundle.WitnessMode}"));

        if (!string.Equals(bundle.AcceptorId, OneVideoUatReceipt.AcceptorBrother, StringComparison.Ordinal))
            throw new OneVideoPublicationFailedException(
                OneVideoPublicationBundle.StageAcceptor,
                Reason($"acceptor-not-brother|acceptor={bundle.AcceptorId}"));

        if (!string.Equals(bundle.Decision, OneVideoUatReceipt.DecisionAccepted, StringComparison.Ordinal))
            throw new OneVideoPublicationFailedException(
                OneVideoPublicationBundle.StageAcceptance,
                Reason($"decision-not-accepted|decision={bundle.Decision}"));
    }

    private static void AssertAxis(string stage, string source, string observed, string expected)
    {
        if (!string.Equals(observed, expected, StringComparison.Ordinal))
            throw new OneVideoPublicationFailedException(
                stage,
                Reason($"{source}-{stage}-mismatch|expected={expected}|observed={observed}"));
    }

    private static byte[] CanonicalJson(OneVideoPublicationBundle r)
    {
        var stripped = r with { BundleHashBlake2b = "", SignatureHex = "" };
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

    public static OneVideoPublicationBundle Sign(
        OneVideoPublicationBundle r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            BundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(OneVideoPublicationBundle r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.BundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
