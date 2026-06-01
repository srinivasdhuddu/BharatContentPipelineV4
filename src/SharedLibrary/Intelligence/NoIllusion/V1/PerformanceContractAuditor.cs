// Bharat Cinema OS - Epic L1 - PerformanceContractAuditor (E33).
//
// Master Plan v2 §11.2 enforcer. Pure-static, deterministic, no I/O.
//
// Audit(beatId, declaration, cms, ens, upcPlan, lipsync, env, esp,
//       rvi, d, eExp, n, acceptSlideshow=false):
//   (1) Verify the signed NoIllusionContractReceipt declaration.
//   (2) If declaration.ContractTag == Slideshow: ONLY pass when the
//       caller explicitly opts in (acceptSlideshow=true). Emit a
//       slideshow receipt with all 8 attestations false (slideshow
//       is the intentional illusion exception).
//   (3) If declaration.ContractTag == RealPerformance:
//       - Verify all 7 upstream signed receipts.
//       - Cross-bind every upstream BeatId == beatId (or for tensor-
//         hash-cross-bound receipts, SourceTensorHashBlake2b ==
//         ens.TensorHashBlake2b).
//       - Compute the 8 attestations from upstream signed content
//         (never from operator-supplied strings).
//       - On ANY attestation false: if acceptSlideshow == true,
//         emit a forced-slideshow receipt with FailedAttestation set
//         and Pass=true (operator accepted the downgrade explicitly);
//         else THROW PerformanceContractAuditFailedException.
//   (4) Sign and return the receipt.
//
// Reason-trace Ns = "cinema.contract.audit".

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Esp.V1;
using SharedLibrary.Intelligence.Rvi.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.NoIllusion.V1;

public static class PerformanceContractAuditor
{
    public const string Ns = "cinema.contract.audit";

    /// <summary>
    /// Audit the 8 No-Illusion attestations against actually-signed
    /// upstream receipts. Returns a signed
    /// <see cref="PerformanceContractReceipt"/>. Throws
    /// <see cref="PerformanceContractAuditFailedException"/> on any
    /// failed attestation unless <paramref name="acceptSlideshow"/>
    /// is true (operator explicitly elects F0-Slideshow downgrade).
    /// </summary>
    public static PerformanceContractReceipt Audit(
        string beatId,
        NoIllusionContractReceipt declaration,
        CmsRigCurveReceipt cms,
        EnsEmotionalTensor ens,
        UpcPerformancePlanReceipt upcPlan,
        LipsyncTruthReceipt lipsync,
        EnvironmentReactivityReceipt env,
        EspBgmReceipt esp,
        RviVfxReceipt rvi,
        BigInteger d,
        BigInteger eExp,
        BigInteger n,
        bool acceptSlideshow = false)
    {
        if (string.IsNullOrWhiteSpace(beatId))
            throw new InvalidOperationException(Reason("beat-id-empty"));
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(cms);
        ArgumentNullException.ThrowIfNull(ens);
        ArgumentNullException.ThrowIfNull(upcPlan);
        ArgumentNullException.ThrowIfNull(lipsync);
        ArgumentNullException.ThrowIfNull(env);
        ArgumentNullException.ThrowIfNull(esp);
        ArgumentNullException.ThrowIfNull(rvi);

        if (!NoIllusionContractSigner.Verify(declaration, eExp, n))
            throw new InvalidOperationException(Reason("declaration-signature-invalid"));

        // --- Slideshow branch (intentional illusion exception). ---
        if (declaration.ContractTag == PerformanceContractTag.Slideshow)
        {
            if (!acceptSlideshow)
                throw new PerformanceContractAuditFailedException(
                    "declaration",
                    Reason("slideshow-not-explicitly-accepted"));

            return SignDraft(new PerformanceContractReceipt(
                Schema: PerformanceContractReceipt.SchemaTag,
                BeatId: beatId,
                StoryAxisTag: esp.StoryAxisTag,
                NativityAxisTag: esp.NativityAxisTag,
                ContractTag: PerformanceContractReceipt.TagSlideshow,
                AttestActRigged: false,
                AttestWalkRealPose: false,
                AttestReactEmotional: false,
                AttestLipsyncPhoneme: false,
                AttestEnvReact: false,
                AttestCameraIntent: false,
                AttestBgmAdaptive: false,
                AttestVfxContextual: false,
                FailedAttestation: "slideshow-elected",
                Pass: true,
                Reason: Reason("slideshow|operator-accepted"),
                DeclarationHashBlake2b: declaration.ContractHashBlake2b,
                CmsRigCurveHashBlake2b: cms.CurveHashBlake2b,
                EnsTensorHashBlake2b: ens.TensorHashBlake2b,
                LipsyncGuardHashBlake2b: lipsync.GuardHashBlake2b,
                EnvironmentGuardHashBlake2b: env.GuardHashBlake2b,
                UpcPlanHashBlake2b: upcPlan.PlanHashBlake2b,
                EspBgmHashBlake2b: esp.BgmHashBlake2b,
                RviVfxHashBlake2b: rvi.VfxHashBlake2b,
                AuditHashBlake2b: "",
                SignatureHex: ""), d, eExp, n);
        }

        if (declaration.ContractTag != PerformanceContractTag.RealPerformance)
            throw new InvalidOperationException(Reason("declaration-tag-unknown"));

        // --- Real-performance branch. ---
        // (a) Verify every upstream signature.
        if (!CmsRigCurveSigner.Verify(cms, eExp, n))
            throw new PerformanceContractAuditFailedException(PerformanceContractReceipt.AttestNameAct, Reason("cms-signature-invalid"));
        if (!EnsEmotionalTensorSigner.Verify(ens, eExp, n))
            throw new PerformanceContractAuditFailedException(PerformanceContractReceipt.AttestNameReact, Reason("ens-signature-invalid"));
        if (!UpcPerformancePlanSigner.Verify(upcPlan, eExp, n))
            throw new PerformanceContractAuditFailedException(PerformanceContractReceipt.AttestNameCameraIntent, Reason("upc-signature-invalid"));
        if (!LipsyncTruthGuard.Verify(lipsync, eExp, n))
            throw new PerformanceContractAuditFailedException(PerformanceContractReceipt.AttestNameLipsync, Reason("lipsync-signature-invalid"));
        if (!EnvironmentReactivityGuard.Verify(env, eExp, n))
            throw new PerformanceContractAuditFailedException(PerformanceContractReceipt.AttestNameEnvReact, Reason("env-signature-invalid"));
        if (!EspBgmSigner.Verify(esp, eExp, n))
            throw new PerformanceContractAuditFailedException(PerformanceContractReceipt.AttestNameBgmAdaptive, Reason("esp-signature-invalid"));
        if (!RviVfxSigner.Verify(rvi, eExp, n))
            throw new PerformanceContractAuditFailedException(PerformanceContractReceipt.AttestNameVfxContextual, Reason("rvi-signature-invalid"));

        // (b) Cross-bind beat / tensor hashes.
        AssertBeat(PerformanceContractReceipt.AttestNameAct, cms.BeatId, beatId);
        AssertBeat(PerformanceContractReceipt.AttestNameReact, ens.BeatId, beatId);
        AssertBeat(PerformanceContractReceipt.AttestNameCameraIntent, upcPlan.BeatId, beatId);
        AssertBeat(PerformanceContractReceipt.AttestNameLipsync, lipsync.BeatId, beatId);
        AssertBeat(PerformanceContractReceipt.AttestNameEnvReact, env.BeatId, beatId);
        AssertBeat(PerformanceContractReceipt.AttestNameBgmAdaptive, esp.BeatId, beatId);
        AssertBeat(PerformanceContractReceipt.AttestNameVfxContextual, rvi.BeatId, beatId);

        AssertTensorHash(PerformanceContractReceipt.AttestNameAct, cms.SourceTensorHashBlake2b, ens.TensorHashBlake2b);
        AssertTensorHash(PerformanceContractReceipt.AttestNameCameraIntent, upcPlan.SourceTensorHashBlake2b, ens.TensorHashBlake2b);
        AssertTensorHash(PerformanceContractReceipt.AttestNameBgmAdaptive, esp.SourceTensorHashBlake2b, ens.TensorHashBlake2b);
        AssertTensorHash(PerformanceContractReceipt.AttestNameVfxContextual, rvi.SourceTensorHashBlake2b, ens.TensorHashBlake2b);

        // (c) Compute the 8 attestations from signed upstream content.
        bool act = HasAnyNonZero(cms.ShoulderWeight, cms.BreathingDepth, cms.EyeFixation, cms.GestureHesitation, cms.BalanceInstability);
        // Walk: real pose curves => at least one locomotion-relevant
        // biomechanics axis (balance instability OR breathing depth)
        // non-trivial AND the CMS curve is bound to a real embodiment.
        bool walk = !string.IsNullOrWhiteSpace(cms.EmbodimentId)
                    && HasAnyNonZero(cms.BalanceInstability, cms.BreathingDepth);
        bool react = HasAnyNonZero(ens.Tension, ens.Divinity, ens.Grief, ens.Intimacy, ens.Awe, ens.Fear, ens.Hope, ens.WarPressure);
        bool lipsyncOk = lipsync.Pass && lipsync.TransitionCount > 0 && lipsync.PhonemeCount > 0;
        bool envReact = env.Pass;
        bool cameraIntent = !string.IsNullOrEmpty(upcPlan.CameraPathHashBlake2b)
                            && upcPlan.CameraPathHashBlake2b.Length == 64;
        bool bgmAdaptive = HasAnyNonZero(esp.AmbientBass, esp.ReverbDepth, esp.HarmonicInstability, esp.SilenceDistribution);
        bool vfxContextual = HasAnyNonZero(rvi.AuraIntensity, rvi.ParticleEmission, rvi.VolumetricEnergy, rvi.DestructionIntensity);

        string failed = FirstFailedAttestation(act, walk, react, lipsyncOk, envReact, cameraIntent, bgmAdaptive, vfxContextual);
        bool allPass = failed.Length == 0;

        // (d) No quiet downgrade.
        if (!allPass && !acceptSlideshow)
            throw new PerformanceContractAuditFailedException(failed, Reason($"attestation-false|attestation={failed}"));

        string contractTagOut = allPass
            ? PerformanceContractReceipt.TagRealPerformance
            : PerformanceContractReceipt.TagSlideshow;
        string reasonOut = allPass
            ? Reason($"real-performance|beat={beatId}")
            : Reason($"forced-slideshow|operator-accepted|failed={failed}");

        return SignDraft(new PerformanceContractReceipt(
            Schema: PerformanceContractReceipt.SchemaTag,
            BeatId: beatId,
            StoryAxisTag: esp.StoryAxisTag,
            NativityAxisTag: esp.NativityAxisTag,
            ContractTag: contractTagOut,
            AttestActRigged: act,
            AttestWalkRealPose: walk,
            AttestReactEmotional: react,
            AttestLipsyncPhoneme: lipsyncOk,
            AttestEnvReact: envReact,
            AttestCameraIntent: cameraIntent,
            AttestBgmAdaptive: bgmAdaptive,
            AttestVfxContextual: vfxContextual,
            FailedAttestation: failed,
            Pass: true,
            Reason: reasonOut,
            DeclarationHashBlake2b: declaration.ContractHashBlake2b,
            CmsRigCurveHashBlake2b: cms.CurveHashBlake2b,
            EnsTensorHashBlake2b: ens.TensorHashBlake2b,
            LipsyncGuardHashBlake2b: lipsync.GuardHashBlake2b,
            EnvironmentGuardHashBlake2b: env.GuardHashBlake2b,
            UpcPlanHashBlake2b: upcPlan.PlanHashBlake2b,
            EspBgmHashBlake2b: esp.BgmHashBlake2b,
            RviVfxHashBlake2b: rvi.VfxHashBlake2b,
            AuditHashBlake2b: "",
            SignatureHex: ""), d, eExp, n);
    }

    private static PerformanceContractReceipt SignDraft(PerformanceContractReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            AuditHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PerformanceContractReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.AuditHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.AuditHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static byte[] CanonicalJson(PerformanceContractReceipt r)
    {
        var stripped = r with { AuditHashBlake2b = "", SignatureHex = "" };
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

    private static bool HasAnyNonZero(params double[] xs)
    {
        for (int i = 0; i < xs.Length; i++)
            if (Math.Abs(xs[i]) > 0.0) return true;
        return false;
    }

    private static string FirstFailedAttestation(bool act, bool walk, bool react, bool lipsyncOk, bool envReact, bool cameraIntent, bool bgmAdaptive, bool vfxContextual)
    {
        if (!act) return PerformanceContractReceipt.AttestNameAct;
        if (!walk) return PerformanceContractReceipt.AttestNameWalk;
        if (!react) return PerformanceContractReceipt.AttestNameReact;
        if (!lipsyncOk) return PerformanceContractReceipt.AttestNameLipsync;
        if (!envReact) return PerformanceContractReceipt.AttestNameEnvReact;
        if (!cameraIntent) return PerformanceContractReceipt.AttestNameCameraIntent;
        if (!bgmAdaptive) return PerformanceContractReceipt.AttestNameBgmAdaptive;
        if (!vfxContextual) return PerformanceContractReceipt.AttestNameVfxContextual;
        return string.Empty;
    }

    private static void AssertBeat(string label, string actual, string expected)
    {
        if (!string.Equals(actual, expected, StringComparison.Ordinal))
            throw new PerformanceContractAuditFailedException(label,
                Reason($"beat-mismatch|attestation={label}|expected={expected}|got={actual}"));
    }

    private static void AssertTensorHash(string label, string actual, string expected)
    {
        if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            throw new PerformanceContractAuditFailedException(label,
                Reason($"tensor-hash-mismatch|attestation={label}|expected={expected}|got={actual}"));
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
