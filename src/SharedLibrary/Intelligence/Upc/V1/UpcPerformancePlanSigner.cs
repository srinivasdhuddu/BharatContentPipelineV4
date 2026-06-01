// Bharat Cinema OS · E47 — UPC signer (orchestrator).

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Esp.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.Rvi.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Upc.V1;

public static class UpcPerformancePlanSigner
{
    public const string Ns = "cinema.upc.plan";

    public static UpcPerformancePlanReceipt Assemble(
        string storyNodeId,
        string nativityLane,
        string embodimentId,
        EnsEmotionalTensor tensor,
        string rigCurvesHashBlake2b,
        string cameraPathHashBlake2b,
        string environmentHashBlake2b,
        string bgmStemsHashBlake2b,
        string vfxCuesHashBlake2b,
        string lipsyncCurvesHashBlake2b)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        if (string.IsNullOrWhiteSpace(storyNodeId)) throw new InvalidOperationException(Reason("story-node-empty"));
        if (string.IsNullOrWhiteSpace(nativityLane)) throw new InvalidOperationException(Reason("nativity-lane-empty"));
        if (string.IsNullOrWhiteSpace(embodimentId)) throw new InvalidOperationException(Reason("embodiment-id-empty"));
        if (string.IsNullOrWhiteSpace(tensor.BeatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("source-tensor-unsigned"));
        if (string.IsNullOrEmpty(rigCurvesHashBlake2b)) throw new InvalidOperationException(Reason("rig-curves-hash-empty"));
        if (string.IsNullOrEmpty(cameraPathHashBlake2b)) throw new InvalidOperationException(Reason("camera-path-hash-empty"));
        if (string.IsNullOrEmpty(environmentHashBlake2b)) throw new InvalidOperationException(Reason("environment-hash-empty"));
        if (string.IsNullOrEmpty(bgmStemsHashBlake2b)) throw new InvalidOperationException(Reason("bgm-stems-hash-empty"));
        if (string.IsNullOrEmpty(vfxCuesHashBlake2b)) throw new InvalidOperationException(Reason("vfx-cues-hash-empty"));
        if (string.IsNullOrEmpty(lipsyncCurvesHashBlake2b)) throw new InvalidOperationException(Reason("lipsync-curves-hash-empty"));

        return new UpcPerformancePlanReceipt(
            Schema: UpcPerformancePlanReceipt.SchemaTag,
            StoryNodeId: storyNodeId,
            NativityLane: nativityLane,
            EmbodimentId: embodimentId,
            BeatId: tensor.BeatId,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            RigCurvesHashBlake2b: rigCurvesHashBlake2b,
            CameraPathHashBlake2b: cameraPathHashBlake2b,
            EnvironmentHashBlake2b: environmentHashBlake2b,
            BgmStemsHashBlake2b: bgmStemsHashBlake2b,
            VfxCuesHashBlake2b: vfxCuesHashBlake2b,
            LipsyncCurvesHashBlake2b: lipsyncCurvesHashBlake2b,
            PlanHashBlake2b: "",
            SignatureHex: "");
    }

    /// <summary>
    /// Convergence-ladder entry point (Epic G6). Same shape as
    /// <see cref="Assemble"/> but takes verified signed receipts
    /// for the four convergent layers (CMS rig, MEI environment,
    /// ESP bgm, RVI vfx) instead of free-string hashes. Each
    /// receipt is asserted signed, beat-bound to the parent tensor,
    /// and source-tensor-hash-bound to the parent tensor. CMS is
    /// also asserted to share <paramref name="embodimentId"/>.
    /// Camera-path + lipsync-curves remain string-hash inputs
    /// (their derivers are not yet in scope for the convergence
    /// ladder). Back-compat string overload preserved above.
    /// </summary>
    public static UpcPerformancePlanReceipt AssembleConverged(
        string storyNodeId,
        string nativityLane,
        string embodimentId,
        EnsEmotionalTensor tensor,
        CmsRigCurveReceipt cms,
        MeiEnvironmentReceipt mei,
        EspBgmReceipt esp,
        RviVfxReceipt rvi,
        string cameraPathHashBlake2b,
        string lipsyncCurvesHashBlake2b)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        ArgumentNullException.ThrowIfNull(cms);
        ArgumentNullException.ThrowIfNull(mei);
        ArgumentNullException.ThrowIfNull(esp);
        ArgumentNullException.ThrowIfNull(rvi);
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b))
            throw new InvalidOperationException(Reason("source-tensor-unsigned"));

        // CMS signed + beat-bound + tensor-bound + embodiment-bound.
        if (string.IsNullOrEmpty(cms.CurveHashBlake2b))
            throw new InvalidOperationException(Reason("cms-unsigned"));
        if (!string.Equals(cms.BeatId, tensor.BeatId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("cms-beat-mismatch"));
        if (!string.Equals(cms.SourceTensorHashBlake2b, tensor.TensorHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("cms-tensor-hash-mismatch"));
        if (!string.Equals(cms.EmbodimentId, embodimentId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("cms-embodiment-mismatch"));

        // MEI signed + beat-bound + tensor-bound.
        if (string.IsNullOrEmpty(mei.EnvironmentHashBlake2b))
            throw new InvalidOperationException(Reason("mei-unsigned"));
        if (!string.Equals(mei.BeatId, tensor.BeatId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("mei-beat-mismatch"));
        if (!string.Equals(mei.SourceTensorHashBlake2b, tensor.TensorHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("mei-tensor-hash-mismatch"));

        // ESP signed + beat-bound + tensor-bound.
        if (string.IsNullOrEmpty(esp.BgmHashBlake2b))
            throw new InvalidOperationException(Reason("esp-unsigned"));
        if (!string.Equals(esp.BeatId, tensor.BeatId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("esp-beat-mismatch"));
        if (!string.Equals(esp.SourceTensorHashBlake2b, tensor.TensorHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("esp-tensor-hash-mismatch"));

        // RVI signed + beat-bound + tensor-bound.
        if (string.IsNullOrEmpty(rvi.VfxHashBlake2b))
            throw new InvalidOperationException(Reason("rvi-unsigned"));
        if (!string.Equals(rvi.BeatId, tensor.BeatId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("rvi-beat-mismatch"));
        if (!string.Equals(rvi.SourceTensorHashBlake2b, tensor.TensorHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("rvi-tensor-hash-mismatch"));

        // Convergence proven; delegate to string-hash Assemble for
        // the canonical receipt shape. Hashes extracted from the
        // verified signed receipts so the resulting plan
        // signature is provably the convergence of the four
        // verified upstream layers.
        return Assemble(
            storyNodeId: storyNodeId,
            nativityLane: nativityLane,
            embodimentId: embodimentId,
            tensor: tensor,
            rigCurvesHashBlake2b: cms.CurveHashBlake2b,
            cameraPathHashBlake2b: cameraPathHashBlake2b,
            environmentHashBlake2b: mei.EnvironmentHashBlake2b,
            bgmStemsHashBlake2b: esp.BgmHashBlake2b,
            vfxCuesHashBlake2b: rvi.VfxHashBlake2b,
            lipsyncCurvesHashBlake2b: lipsyncCurvesHashBlake2b);
    }

    private static byte[] CanonicalJson(UpcPerformancePlanReceipt r)
    {
        var stripped = r with { PlanHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static UpcPerformancePlanReceipt Sign(UpcPerformancePlanReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            PlanHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(UpcPerformancePlanReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.PlanHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.PlanHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
