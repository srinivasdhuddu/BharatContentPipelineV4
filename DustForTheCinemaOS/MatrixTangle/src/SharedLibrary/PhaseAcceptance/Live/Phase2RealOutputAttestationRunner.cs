// P2.12 Addendum — LIVE runner that walks every canonical story
// through the existing P2.7 Blender dispatch + P2.8 ffmpeg concat
// mux drivers, hashes each final mp4 (Blake2b-256), and writes a
// signed `Phase2RealOutputAttestationReceipt` to a JSON sidecar.
//
// NOT in Vow-11 charter — namespace contains `Live`. Env-gated by
// `RUN_REAL_PHASE2=1`, `BCP_BLENDER_EXE`, `BCP_FFMPEG_EXE`.
//
// Reason-trace Ns: cinema.phase2.real-output-attestation.live.
//
// HONEST DEFERRAL (Vow-12):
//   • First failed shot halts the whole run (no per-shot retry).
//   • Renderer determinism across machines is NOT asserted (P2.7
//     deferral #3 carries through); operator host label is captured
//     in the receipt for review.
//   • The receipt is a one-time operator artefact; charter tests
//     pin its SHAPE, not the concrete byte hashes.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Numerics;
using SharedLibrary.FirstOutput;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.PhaseAcceptance;
using SharedLibrary.Receipts;
using SharedLibrary.RenderDispatch.Live;
using SharedLibrary.StoryBundle;
using SharedLibrary.StoryBundle.Live;

namespace SharedLibrary.PhaseAcceptance.Live;

/// <summary>P2.12 Addendum Live — per-story result.</summary>
public sealed record Phase2StoryRealOutputResult(
    string  StoryId,
    bool    GatePass,
    int     ShotsAttempted,
    int     ShotsSucceeded,
    bool    MuxSuccess,
    string  FinalMp4AbsPath,
    string  FinalMp4RelPath,
    long    FinalMp4Bytes,
    string  FinalMp4Blake2bHex,
    bool    Success,
    string  Reason);

/// <summary>P2.12 Addendum Live — aggregate result.</summary>
public sealed record Phase2RealOutputRunResult(
    int                                       StoryCount,
    ImmutableArray<Phase2StoryRealOutputResult> PerStory,
    bool                                      AllSucceeded,
    string                                    SignedReceiptAbsPath,
    string                                    Reason);

/// <summary>P2.12 Addendum LIVE runner — env-gated, NOT in charter.</summary>
public static class Phase2RealOutputAttestationRunner
{
    public const string Ns = "cinema.phase2.real-output-attestation.live";

    public const string EnvFlag       = "RUN_REAL_PHASE2";
    public const string EnvBlenderExe = "BCP_BLENDER_EXE";
    public const string EnvFfmpegExe  = "BCP_FFMPEG_EXE";

    /// <summary>
    /// Walk every canonical story end-to-end. Caller supplies
    /// absolute paths + the parent acceptance hash (binds this
    /// attestation to the signed P2.12 in-band seal).
    /// </summary>
    public static Phase2RealOutputRunResult Invoke(
        string     blenderExeAbsPath,
        string     ffmpegExeAbsPath,
        string     repoRootAbsPath,
        TimeSpan   perStepTimeout,
        string     parentAcceptanceHashHex,
        string     operatorId,
        string     blenderVersion,
        string     ffmpegVersion,
        string     hostMachineLabel,
        string     generatedAtUtcIso,
        BigInteger signD,
        BigInteger signE,
        BigInteger signN)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(blenderExeAbsPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(ffmpegExeAbsPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRootAbsPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(parentAcceptanceHashHex);
        if (!File.Exists(blenderExeAbsPath))
            throw new FileNotFoundException(Ns + "|blender-missing|" + blenderExeAbsPath);
        if (!File.Exists(ffmpegExeAbsPath))
            throw new FileNotFoundException(Ns + "|ffmpeg-missing|"  + ffmpegExeAbsPath);

        var all          = AllStoriesFirstOutputMatrix.PlanAll();
        var perStoryList = new List<Phase2StoryRealOutputResult>(all.PerStoryPlans.Length);
        bool allOk       = true;

        foreach (var plan in all.PerStoryPlans)
        {
            string storyId = plan.StoryId;

            if (!plan.GatePublishAllowed)
            {
                perStoryList.Add(EmptyResult(storyId, plan,
                    Ns + "|gate-blocked|story=" + storyId, gatePass: false));
                allOk = false;
                break;
            }

            // Per-shot Blender renders.
            int succeeded = 0;
            bool shotFail = false;
            foreach (var shot in plan.PerShotDispatchPlans)
            {
                var r = BlenderSubprocessDriver.Invoke(
                    shot, blenderExeAbsPath, repoRootAbsPath, perStepTimeout);
                if (r.Success) succeeded++;
                else
                {
                    perStoryList.Add(new Phase2StoryRealOutputResult(
                        StoryId:            storyId,
                        GatePass:           true,
                        ShotsAttempted:     plan.PerShotDispatchPlans.Length,
                        ShotsSucceeded:     succeeded,
                        MuxSuccess:         false,
                        FinalMp4AbsPath:    "",
                        FinalMp4RelPath:    plan.ExpectedFinalOutputRelPath,
                        FinalMp4Bytes:      0,
                        FinalMp4Blake2bHex: "",
                        Success:            false,
                        Reason:             Ns + "|shot-failed|story=" + storyId
                                              + "|shot=" + shot.ShotKey
                                              + "|exit=" + r.ExitCode
                                              + "|stderr=" + r.StdErrTail));
                    shotFail = true;
                    allOk    = false;
                    break;
                }
            }
            if (shotFail) break;

            // Final concat-mux.
            var bundle = StoryOutputBundleMatrix.Plan(storyId);
            var mux    = FfmpegConcatMuxDriver.Invoke(
                bundle, ffmpegExeAbsPath, repoRootAbsPath, perStepTimeout);

            string finalAbs = Path.GetFullPath(
                Path.Combine(repoRootAbsPath, bundle.FinalOutputRelPath));
            long  bytes     = mux.Success && File.Exists(finalAbs)
                              ? new FileInfo(finalAbs).Length : 0L;
            string hashHex  = "";
            if (bytes > 0)
            {
                var fileBytes = File.ReadAllBytes(finalAbs);
                hashHex = Convert.ToHexString(Blake2bHash.Hash(fileBytes, 32).Digest);
            }

            bool ok = mux.Success && bytes > 0;
            perStoryList.Add(new Phase2StoryRealOutputResult(
                StoryId:            storyId,
                GatePass:           true,
                ShotsAttempted:     plan.PerShotDispatchPlans.Length,
                ShotsSucceeded:     succeeded,
                MuxSuccess:         mux.Success,
                FinalMp4AbsPath:    finalAbs,
                FinalMp4RelPath:    bundle.FinalOutputRelPath,
                FinalMp4Bytes:      bytes,
                FinalMp4Blake2bHex: hashHex,
                Success:            ok,
                Reason:             Ns + "|story=" + storyId
                                      + "|shots=" + succeeded + "/" + plan.PerShotDispatchPlans.Length
                                      + "|mux=" + (mux.Success ? "ok" : "fail")
                                      + "|bytes=" + bytes));
            if (!ok) { allOk = false; break; }
        }

        // Sign and write the attestation receipt.
        var rows = perStoryList
            .Where(s => s.Success)
            .Select(s => new Phase2RealOutputAttestationRow(
                StoryId:           s.StoryId,
                FinalMp4RelPath:   s.FinalMp4RelPath,
                FinalMp4Bytes:     s.FinalMp4Bytes,
                FinalMp4Blake2bHex: s.FinalMp4Blake2bHex))
            .OrderBy(r => r.StoryId, StringComparer.Ordinal)
            .ToImmutableArray();

        var rowsForCanon = rows.Select(r => new Phase2RealOutputRow(
            r.StoryId, r.FinalMp4RelPath, r.FinalMp4Bytes, r.FinalMp4Blake2bHex))
            .ToImmutableArray();
        string canon   = Phase2RealOutputAttestationMatrix.Canonicalize(rowsForCanon);
        string attHash = Phase2RealOutputAttestationMatrix.AttestationHashHex(rowsForCanon);

        var receipt = new Phase2RealOutputAttestationReceipt(
            Schema:                  Phase2RealOutputAttestationReceipt.SchemaTag,
            RowCount:                rows.Length,
            Rows:                    rows,
            RowsCanonical:           canon,
            AttestationHashHex:      attHash,
            ParentAcceptanceHashHex: parentAcceptanceHashHex,
            GeneratedAtUtcIso:       generatedAtUtcIso,
            OperatorId:              operatorId,
            BlenderVersion:          blenderVersion,
            FfmpegVersion:           ffmpegVersion,
            HostMachineLabel:        hostMachineLabel,
            ContentHashBlake2b:      "",
            SignatureHex:            "");
        var signed = Phase2RealOutputAttestationReceiptSigner.Sign(
            receipt, signD, signE, signN);

        var opts = new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented        = true,
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
        };
        string jsonAbsPath = Path.GetFullPath(Path.Combine(
            repoRootAbsPath, "samples", "phase2-acceptance",
            "real-output-attestation.json"));
        Directory.CreateDirectory(Path.GetDirectoryName(jsonAbsPath)!);
        File.WriteAllText(jsonAbsPath,
            System.Text.Json.JsonSerializer.Serialize(signed, opts));

        return new Phase2RealOutputRunResult(
            StoryCount:           perStoryList.Count,
            PerStory:             perStoryList.ToImmutableArray(),
            AllSucceeded:         allOk && perStoryList.Count == 13,
            SignedReceiptAbsPath: jsonAbsPath,
            Reason:               Ns + "|stories=" + perStoryList.Count
                                    + "|ok=" + allOk + "|att=" + attHash);
    }

    private static Phase2StoryRealOutputResult EmptyResult(
        string storyId, StoryFirstOutputPlan plan, string reason, bool gatePass)
        => new Phase2StoryRealOutputResult(
            StoryId:            storyId,
            GatePass:           gatePass,
            ShotsAttempted:     plan.PerShotDispatchPlans.Length,
            ShotsSucceeded:     0,
            MuxSuccess:         false,
            FinalMp4AbsPath:    "",
            FinalMp4RelPath:    plan.ExpectedFinalOutputRelPath,
            FinalMp4Bytes:      0,
            FinalMp4Blake2bHex: "",
            Success:            false,
            Reason:             reason);
}
