// Bharat Cinema OS - Phase L-WIT - OneVideoWitness.
//
// Binds the L6 OneVideoLaunchReceipt to the actual on-disk mp4 + wav
// artefacts produced by the real engine layer. Pure-static. Two
// surfaces:
//
//   1) Witness(launch, mp4Path, wavPath, d, e, n) - the binding
//      kernel. Verifies the launch receipt (signature + Pass +
//      locked-cell axis pin), validates that both files exist
//      and are non-empty, reads their bytes, hashes them via
//      Blake2b-256, computes a binding hash over
//      (launchHash, mp4Hash, wavHash), reads the WitnessMode
//      from RUN_REAL_RENDER, and signs the receipt.
//
//   2) RequireRealEngineWitness(receipt) - the production-gate
//      surface. UAT / Grand UX / Deploy MUST call this to refuse
//      charter-stub witnesses. Throws if WitnessMode is not
//      "real-engine". Charter never calls this.
//
// Vow 8 honesty: Witness(...) NEVER claims real-engine output
// when the env gate is off. It hashes WHATEVER bytes you give
// it (real or stub) and signs the env-derived WitnessMode so
// downstream cannot mistake a charter-stub artefact for a real
// engine one. No silent substitution.
//
// Reason-trace Ns = "cinema.witness.onevideo".

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Launch.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Witness.V1;

public sealed class OneVideoWitnessFailedException : Exception
{
    public string Stage { get; }
    public OneVideoWitnessFailedException(string stage, string reason)
        : base(reason)
    {
        Stage = stage;
    }
}

public static class OneVideoWitness
{
    public const string Ns = "cinema.witness.onevideo";
    public const string GateEnvVar = "RUN_REAL_RENDER";

    /// <summary>
    /// True iff RUN_REAL_RENDER env var is exactly "1". Charter
    /// suite never has this set; UAT / Grand UX / Deploy require
    /// it set.
    /// </summary>
    public static bool IsRealEngineMode() =>
        string.Equals(Environment.GetEnvironmentVariable(GateEnvVar), "1", StringComparison.Ordinal);

    /// <summary>
    /// Pure binding kernel. Reads mp4 + wav bytes from disk,
    /// hashes them, binds them to the signed L6 launch receipt,
    /// signs the witness receipt. The WitnessMode field is set
    /// from the RUN_REAL_RENDER env var AT INVOCATION TIME and
    /// is signed - vow 8 honesty axis.
    /// </summary>
    public static OneVideoWitnessReceipt Witness(
        AxisCell axisCell,
        OneVideoLaunchReceipt launch,
        string mp4Path,
        string wavPath,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(axisCell);
        ArgumentNullException.ThrowIfNull(launch);
        ArgumentNullException.ThrowIfNull(mp4Path);
        ArgumentNullException.ThrowIfNull(wavPath);

        // (1) Launch signature.
        if (string.IsNullOrEmpty(launch.LaunchHashBlake2b) || string.IsNullOrEmpty(launch.SignatureHex))
            throw new OneVideoWitnessFailedException(
                OneVideoWitnessReceipt.StageLaunchSignature,
                Reason("launch-unsigned"));
        if (!OneVideoLaunchGate.Verify(launch, eExp, n))
            throw new OneVideoWitnessFailedException(
                OneVideoWitnessReceipt.StageLaunchSignature,
                Reason("launch-signature-invalid"));

        // (2) Launch Pass flag.
        if (!launch.Pass)
            throw new OneVideoWitnessFailedException(
                OneVideoWitnessReceipt.StageLaunchPass,
                Reason($"launch-not-pass|failedStage={launch.FailedStage}|{launch.Reason}"));

        // (3) Operator AxisCell cross-binding. N18 Phase U Wave U.2:
        // the witness asserts the launch's three axes match the
        // operator-supplied AxisCell. Story is now data, not a const.
        AssertAxis(
            OneVideoWitnessReceipt.StageStoryAxis,
            "launch-story",
            launch.StoryAxisTag,
            axisCell.StoryAxisTag);
        AssertAxis(
            OneVideoWitnessReceipt.StageNativityAxis,
            "launch-nativity",
            launch.NativityAxisTag,
            axisCell.NativityAxisTag);
        AssertAxis(
            OneVideoWitnessReceipt.StageFormatAxis,
            "launch-format",
            launch.FormatAxisTag,
            axisCell.FormatAxisTag);

        // (4) mp4 artefact.
        if (string.IsNullOrWhiteSpace(mp4Path))
            throw new OneVideoWitnessFailedException(
                OneVideoWitnessReceipt.StageMp4,
                Reason("mp4-path-empty"));
        if (!File.Exists(mp4Path))
            throw new OneVideoWitnessFailedException(
                OneVideoWitnessReceipt.StageMp4,
                Reason($"mp4-missing|path={mp4Path}"));
        var mp4Bytes = File.ReadAllBytes(mp4Path);
        if (mp4Bytes.Length == 0)
            throw new OneVideoWitnessFailedException(
                OneVideoWitnessReceipt.StageMp4,
                Reason($"mp4-empty|path={mp4Path}"));
        var mp4Hash = Convert.ToHexString(Blake2bHash.Hash(mp4Bytes, 32).Digest);

        // (5) wav artefact.
        if (string.IsNullOrWhiteSpace(wavPath))
            throw new OneVideoWitnessFailedException(
                OneVideoWitnessReceipt.StageWav,
                Reason("wav-path-empty"));
        if (!File.Exists(wavPath))
            throw new OneVideoWitnessFailedException(
                OneVideoWitnessReceipt.StageWav,
                Reason($"wav-missing|path={wavPath}"));
        var wavBytes = File.ReadAllBytes(wavPath);
        if (wavBytes.Length == 0)
            throw new OneVideoWitnessFailedException(
                OneVideoWitnessReceipt.StageWav,
                Reason($"wav-empty|path={wavPath}"));
        var wavHash = Convert.ToHexString(Blake2bHash.Hash(wavBytes, 32).Digest);

        // (6) Binding hash over (launch | mp4 | wav).
        var bindingPayload = Encoding.UTF8.GetBytes(
            $"cinema.witness.onevideo.binding|{launch.LaunchHashBlake2b}|{mp4Hash}|{wavHash}");
        var bindingHash = Convert.ToHexString(Blake2bHash.Hash(bindingPayload, 32).Digest);

        // (7) Honesty axis - signed.
        var mode = IsRealEngineMode()
            ? OneVideoWitnessReceipt.WitnessModeRealEngine
            : OneVideoWitnessReceipt.WitnessModeCharterStub;

        var draft = new OneVideoWitnessReceipt(
            Schema: OneVideoWitnessReceipt.SchemaTag,
            StoryAxisTag: axisCell.StoryAxisTag,
            NativityAxisTag: axisCell.NativityAxisTag,
            FormatAxisTag: axisCell.FormatAxisTag,
            WitnessMode: mode,
            LaunchHashBlake2b: launch.LaunchHashBlake2b,
            Mp4Path: mp4Path,
            Mp4SizeBytes: mp4Bytes.LongLength,
            Mp4HashBlake2b: mp4Hash,
            WavPath: wavPath,
            WavSizeBytes: wavBytes.LongLength,
            WavHashBlake2b: wavHash,
            BindingHashBlake2b: bindingHash,
            Reason: Reason($"witnessed|mode={mode}|mp4Size={mp4Bytes.LongLength.ToString(CultureInfo.InvariantCulture)}|wavSize={wavBytes.LongLength.ToString(CultureInfo.InvariantCulture)}"),
            WitnessHashBlake2b: "",
            SignatureHex: "");

        return Sign(draft, d, eExp, n);
    }

    /// <summary>
    /// Production gate. UAT / Grand UX / Deploy MUST call this on
    /// every OneVideoWitnessReceipt before treating it as a
    /// real-engine witness. Throws if the signed WitnessMode is
    /// not "real-engine". Charter never calls this.
    /// </summary>
    public static void RequireRealEngineWitness(OneVideoWitnessReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (!string.Equals(receipt.WitnessMode, OneVideoWitnessReceipt.WitnessModeRealEngine, StringComparison.Ordinal))
            throw new OneVideoWitnessFailedException(
                OneVideoWitnessReceipt.StageMode,
                Reason($"witness-mode-not-real-engine|mode={receipt.WitnessMode}"));
    }

    private static void AssertAxis(string stage, string source, string observed, string expected)
    {
        if (!string.Equals(observed, expected, StringComparison.Ordinal))
            throw new OneVideoWitnessFailedException(
                stage,
                Reason($"{source}-{stage}-mismatch|expected={expected}|observed={observed}"));
    }

    private static byte[] CanonicalJson(OneVideoWitnessReceipt r)
    {
        var stripped = r with { WitnessHashBlake2b = "", SignatureHex = "" };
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

    public static OneVideoWitnessReceipt Sign(
        OneVideoWitnessReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            WitnessHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(OneVideoWitnessReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.WitnessHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.WitnessHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
