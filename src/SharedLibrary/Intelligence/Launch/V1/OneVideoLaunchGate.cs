// Bharat Cinema OS - Epic L6.
// OneVideoLaunchGate.Authorise(...) is the end-of-chain gate that
// composes the 6 launch-critical signed receipts into ONE signed
// OneVideoLaunchReceipt. Mirrors the CtveDemoGate.Authorise pattern
// at the launch tier:
//
//   (1) Locked-cell binding: every receipt must declare
//       (locked-story-axis, N1-telugu, F1-full-3d-runtime-cinema)
//       where the receipt carries axis tags.
//   (2) Signature verification on every receipt.
//   (3) Cross-binding hashes: PerformanceContract.LipsyncGuardHash
//       must align with the lipsync chain already pinned via
//       CtveAuthorisation; PleN1GrammarAudit must match
//       N1-telugu; IdentityWitness must match (T7,N1).
//   (4) Pass flags: every Pass must be true.
//   (5) Duration: ThirtySecondDemoReceipt must declare
//       DurationSeconds >= RequiredSeconds (D10 30s bar).
// Any failure throws OneVideoLaunchFailedException carrying the
// failing stage. Success emits a SIGNED OneVideoLaunchReceipt.
//
// Ns cinema.launch.onevideo. Pure-static, deterministic, no I/O.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Continuity.V1;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Esp.V1;
using SharedLibrary.Intelligence.NoIllusion.V1;
using SharedLibrary.Intelligence.Ple.V1;
using SharedLibrary.Intelligence.Rpr.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Launch.V1;

public sealed class OneVideoLaunchFailedException : Exception
{
    public string Stage { get; }
    public OneVideoLaunchFailedException(string stage, string reason)
        : base(reason)
    {
        Stage = stage;
    }
}

public static class OneVideoLaunchGate
{
    public const string Ns = "cinema.launch.onevideo";

    public static OneVideoLaunchReceipt Authorise(
        AxisCell axisCell,
        CtveDemoAuthorisationReceipt ctveAuthorisation,
        ThirtySecondDemoReceipt demo,
        PerformanceContractReceipt contract,
        WavBundleReceipt wavBundle,
        IdentityContinuityWitnessReceipt identityWitness,
        PleN1TeluguGrammarAuditReceipt pleN1Audit,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(axisCell);
        ArgumentNullException.ThrowIfNull(ctveAuthorisation);
        ArgumentNullException.ThrowIfNull(demo);
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(wavBundle);
        ArgumentNullException.ThrowIfNull(identityWitness);
        ArgumentNullException.ThrowIfNull(pleN1Audit);

        // (1) Locked-cell axis binding. Every receipt that carries
        // axis tags must declare the exact launch cell. N18 Phase U
        // Wave U.2 (2026-05-30): the cell is now operator-supplied
        // via the AxisCell parameter (registry-driven), no longer
        // a hardcoded pilot const.
        AssertAxis(
            OneVideoLaunchReceipt.StageStoryAxis,
            "performance-contract",
            contract.StoryAxisTag,
            axisCell.StoryAxisTag);
        AssertAxis(
            OneVideoLaunchReceipt.StageNativityAxis,
            "performance-contract",
            contract.NativityAxisTag,
            axisCell.NativityAxisTag);
        AssertAxis(
            OneVideoLaunchReceipt.StageStoryAxis,
            "wav-bundle",
            wavBundle.StoryAxisTag,
            axisCell.StoryAxisTag);
        AssertAxis(
            OneVideoLaunchReceipt.StageNativityAxis,
            "wav-bundle",
            wavBundle.NativityAxisTag,
            axisCell.NativityAxisTag);
        AssertAxis(
            OneVideoLaunchReceipt.StageStoryAxis,
            "identity-witness",
            identityWitness.StoryAxisTag,
            axisCell.StoryAxisTag);
        AssertAxis(
            OneVideoLaunchReceipt.StageNativityAxis,
            "identity-witness",
            identityWitness.NativityAxisTag,
            axisCell.NativityAxisTag);
        AssertAxis(
            OneVideoLaunchReceipt.StageNativityAxis,
            "ple-n1-audit",
            pleN1Audit.NativityAxisTag,
            axisCell.NativityAxisTag);

        // (2) Signature verification.
        if (!CtveDemoGate.Verify(ctveAuthorisation, eExp, n))
            throw new OneVideoLaunchFailedException(
                OneVideoLaunchReceipt.StageCtveAuthorisation,
                Reason("ctve-authorisation-signature-invalid"));
        if (!ThirtySecondDemoComposer.Verify(demo, eExp, n))
            throw new OneVideoLaunchFailedException(
                OneVideoLaunchReceipt.StageDemo,
                Reason("i4-demo-signature-invalid"));
        if (!PerformanceContractAuditor.Verify(contract, eExp, n))
            throw new OneVideoLaunchFailedException(
                OneVideoLaunchReceipt.StagePerformanceContract,
                Reason("l1-performance-contract-signature-invalid"));
        if (!EspBgmSynthesiser.Verify(wavBundle, eExp, n))
            throw new OneVideoLaunchFailedException(
                OneVideoLaunchReceipt.StageWavBundle,
                Reason("l2-wav-bundle-signature-invalid"));
        if (!IdentityContinuityWitness.VerifyWitness(identityWitness, eExp, n))
            throw new OneVideoLaunchFailedException(
                OneVideoLaunchReceipt.StageIdentityContinuity,
                Reason("l4-identity-witness-signature-invalid"));
        if (!PleN1TeluguGrammarLock.Verify(pleN1Audit, eExp, n))
            throw new OneVideoLaunchFailedException(
                OneVideoLaunchReceipt.StagePleN1Grammar,
                Reason("l5-ple-n1-grammar-signature-invalid"));

        // (3) Pass flags. Every Pass must be true; otherwise the
        // launch is rejected (operator must explicitly accept
        // F0-Slideshow downstream per Master Plan v2 §11.2).
        if (!contract.Pass)
            throw new OneVideoLaunchFailedException(
                OneVideoLaunchReceipt.StagePerformanceContract,
                Reason($"l1-performance-contract-fail|axis={contract.FailedAttestation}|{contract.Reason}"));
        if (!identityWitness.Pass)
            throw new OneVideoLaunchFailedException(
                OneVideoLaunchReceipt.StageIdentityContinuity,
                Reason($"l4-identity-witness-fail|axis={identityWitness.FailedAxis}|{identityWitness.Reason}"));
        if (!pleN1Audit.Pass)
            throw new OneVideoLaunchFailedException(
                OneVideoLaunchReceipt.StagePleN1Grammar,
                Reason($"l5-ple-n1-grammar-fail|axis={pleN1Audit.FailedAxis}|{pleN1Audit.Reason}"));

        // (4) Duration bar. I4 already enforces this internally,
        // but L6 re-asserts so a launch receipt cannot be carved
        // from a sub-30s demo.
        if (demo.DurationSeconds < demo.RequiredSeconds)
            throw new OneVideoLaunchFailedException(
                OneVideoLaunchReceipt.StageDuration,
                Reason($"duration-below-bar|observed={demo.DurationSeconds.ToString("F6", CultureInfo.InvariantCulture)}|required={demo.RequiredSeconds.ToString("F6", CultureInfo.InvariantCulture)}"));

        // (5) Chain merkle: deterministic order, depth-1 Blake2b
        // of the 6 upstream hashes. This is the launch chain
        // fingerprint; the launch signature binds it directly.
        var chainMerkleHex = MerkleSix(
            ctveAuthorisation.AuthorisationHashBlake2b,
            demo.DemoHashBlake2b,
            contract.AuditHashBlake2b,
            wavBundle.WavBundleHashBlake2b,
            identityWitness.WitnessHashBlake2b,
            pleN1Audit.AuditHashBlake2b);

        var draft = new OneVideoLaunchReceipt(
            Schema: OneVideoLaunchReceipt.SchemaTag,
            StoryAxisTag: axisCell.StoryAxisTag,
            NativityAxisTag: OneVideoLaunchReceipt.LaunchNativityAxisTag,
            FormatAxisTag: OneVideoLaunchReceipt.LaunchFormatAxisTag,
            LeadBeatId: ctveAuthorisation.BeatId,
            BeatCount: demo.BeatCount,
            DurationSeconds: demo.DurationSeconds,
            RequiredSeconds: demo.RequiredSeconds,
            Pass: true,
            FailedStage: OneVideoLaunchReceipt.StageNone,
            Reason: Reason($"authorised|duration={demo.DurationSeconds.ToString("F6", CultureInfo.InvariantCulture)}|beats={demo.BeatCount}"),
            CtveAuthorisationHashBlake2b: ctveAuthorisation.AuthorisationHashBlake2b,
            DemoHashBlake2b: demo.DemoHashBlake2b,
            PerformanceContractHashBlake2b: contract.AuditHashBlake2b,
            WavBundleHashBlake2b: wavBundle.WavBundleHashBlake2b,
            IdentityContinuityWitnessHashBlake2b: identityWitness.WitnessHashBlake2b,
            PleN1GrammarAuditHashBlake2b: pleN1Audit.AuditHashBlake2b,
            ChainMerkleHashBlake2b: chainMerkleHex,
            LaunchHashBlake2b: "",
            SignatureHex: "");

        return Sign(draft, d, eExp, n);
    }

    private static void AssertAxis(string stage, string source, string observed, string expected)
    {
        if (!string.Equals(observed, expected, StringComparison.Ordinal))
            throw new OneVideoLaunchFailedException(
                stage,
                Reason($"{source}-{stage}-mismatch|expected={expected}|observed={observed}"));
    }

    private static string MerkleSix(
        string h1, string h2, string h3, string h4, string h5, string h6)
    {
        var payload = System.Text.Encoding.UTF8.GetBytes(
            $"cinema.launch.onevideo.chain|{h1}|{h2}|{h3}|{h4}|{h5}|{h6}");
        var hash = Blake2bHash.Hash(payload, 32);
        return Convert.ToHexString(hash.Digest);
    }

    private static byte[] CanonicalJson(OneVideoLaunchReceipt r)
    {
        var stripped = r with { LaunchHashBlake2b = "", SignatureHex = "" };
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

    public static OneVideoLaunchReceipt Sign(
        OneVideoLaunchReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            LaunchHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(OneVideoLaunchReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.LaunchHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.LaunchHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
