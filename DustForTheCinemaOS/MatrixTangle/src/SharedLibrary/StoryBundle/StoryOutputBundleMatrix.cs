// P2.8 — Signed pin of the per-story output bundle composer
// contract for the Bharat Five-Tier cinema pipeline. Fuses ALL six
// upstream Phase-2 contracts (P2.1 budget + P2.3 storyboard +
// P2.4 voice + P2.5 motif + P2.6 rig + P2.7 dispatch) into one
// deterministic per-story bundle plan + ffmpeg concat-demuxer
// argv canonical. Pure-static, sealed, deterministic.
// Reason-trace Ns: cinema.phase2.story-bundle.
//
// AUDIT (2026-05-18, audit-before-draft Rule 13):
//   • Existing `SharedLibrary.Intelligence.GrandUx.V1.OneVideoPublicationComposer`
//     is a deploy-bundle composer (L6 launch + L-WIT witness + UAT
//     receipts) — different surface; cannot mux per-shot MP4s.
//   • Existing `ActionComposer` / `ThirtySecondDemoComposer` /
//     `DigestComposer` are kernel-only different surfaces.
//   • Greenfield zone for `SharedLibrary/StoryBundle/`.
//
// HONEST DEFERRAL (Vow-12):
//   This primitive pins (1) the deterministic per-story bundle PLAN
//   (input shots from P2.7, ffmpeg concat argv, output path, six
//   upstream contract hashes), and (2) the signed manifest receipt
//   that downstream stages must obey. It does NOT invoke ffmpeg
//   (Live half), does NOT mux Telugu TTS audio (P2.10+ when
//   real-render mp4s exist), does NOT generate subtitles
//   (Phase 4+), and does NOT cover the legal-consent gate (P2.9).

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.KrishnaRig;
using SharedLibrary.MotifBinding;
using SharedLibrary.RenderBudget;
using SharedLibrary.RenderDispatch;
using SharedLibrary.Storyboard;
using SharedLibrary.Voice;

namespace SharedLibrary.StoryBundle;

/// <summary>P2.8 — one resolved per-story output bundle plan.</summary>
public sealed record StoryOutputBundlePlan(
    string                  StoryId,
    string                  Tier,
    int                     ShotCount,
    int                     Fps,
    int                     Width,
    int                     Height,
    int                     PerShotFrameCount,
    int                     TotalFrames,
    double                  TotalDurationSec,
    double                  ToleranceSec,
    string                  BudgetContractHashHex,
    string                  StoryboardContractHashHex,
    string                  VoiceContractHashHex,
    string                  MotifContractHashHex,
    string                  RigContractHashHex,
    string                  DispatchContractHashHex,
    ImmutableArray<string>  PerShotInputRelPaths,
    string                  ConcatListRelPath,
    string                  FinalOutputRelPath,
    string                  FfmpegArgvCanonical,
    string                  Reason);

/// <summary>
/// P2.8 — Pure-static pin of the per-story output bundle composer
/// contract. Fuses P2.1 + P2.3 + P2.4 + P2.5 + P2.6 + P2.7 and
/// derives the canonical ffmpeg concat-demuxer argv.
/// </summary>
public static class StoryOutputBundleMatrix
{
    public const string Ns                  = "cinema.phase2.story-bundle";
    public const string FfmpegExe           = "ffmpeg";
    public const string OutputRoot          = "outputs";
    public const string FinalOutputFileName = "final.mp4";
    public const string ConcatListFileName  = "concat.txt";

    // Hash prefix width (first 16 hex of Blake2b-256 = 64 bits).
    private const int HashPrefixHexChars    = 16;

    /// <summary>Canonical StoryIds sorted Ordinal (13 entries — mirrors P2.7).</summary>
    public static readonly ImmutableArray<string> CanonicalStoryIds =
        BlenderShotDispatchMatrix.CanonicalStoryIds;

    /// <summary>Build the bundle plan for every canonical story.</summary>
    public static ImmutableArray<StoryOutputBundlePlan> PlanAll()
    {
        var b = ImmutableArray.CreateBuilder<StoryOutputBundlePlan>(CanonicalStoryIds.Length);
        foreach (var s in CanonicalStoryIds) b.Add(Plan(s));
        return b.ToImmutable();
    }

    /// <summary>Build the bundle plan for one story.</summary>
    public static StoryOutputBundlePlan Plan(string storyId)
    {
        ArgumentNullException.ThrowIfNull(storyId);

        // ----- Upstream rows -----
        // P2.1 budget covers T01..T09 only; T10..T13 are P2.1-deferred
        // (DeferredStoryIds). Tier authority for all 13 is P2.3
        // storyboard (mirrors P2.7 dispatch). For deferred stories we
        // fall back to tier-derived tolerance defaults.
        TierRenderBudgetRow? budgetRow = null;
        foreach (var r in TierRenderBudgetMatrix.Rows)
            if (string.Equals(r.StoryId, storyId, StringComparison.Ordinal))
            { budgetRow = r; break; }

        var sbRow     = StoryboardShotMatrix.For(storyId);
        var voiceRow  = TeluguVoiceBeatBudgetMatrix.For(storyId);
        var motifRow  = StoryMotifBindingMatrix.For(storyId);
        var rigRow    = StorySceneRigBindingMatrix.For(storyId);
        var shots     = BlenderShotDispatchMatrix.PlanAll(storyId);

        // ----- Cross-matrix alignment guards -----
        if (shots.Length != sbRow.ShotCount)
            throw new InvalidOperationException(
                Ns + "|shot-count-mismatch|" + storyId
                + "|dispatch=" + shots.Length
                + "|storyboard=" + sbRow.ShotCount);
        if (budgetRow is not null &&
            !string.Equals(sbRow.Tier, budgetRow.Tier, StringComparison.Ordinal))
            throw new InvalidOperationException(
                Ns + "|tier-mismatch|" + storyId
                + "|storyboard=" + sbRow.Tier
                + "|budget=" + budgetRow.Tier);

        string tier = sbRow.Tier;

        // ----- Derived fields -----
        int    fps                 = shots[0].Fps;
        int    width               = shots[0].Width;
        int    height              = shots[0].Height;
        int    perShotFrameCount   = shots[0].FrameCount;
        int    totalFrames         = shots.Sum(s => s.FrameCount);
        double totalDurationSec    = shots.Sum(s => s.DurationSec);
        double toleranceSec        = budgetRow?.ToleranceSec ?? DefaultToleranceForTier(tier);

        // ----- Per-shot input paths (already canonical from P2.7) -----
        var perShotInputPaths = shots.Select(s => s.OutputRelPath).ToImmutableArray();

        // ----- Canonical bundle output paths -----
        string concatListRelPath  = OutputRoot + "/" + storyId + "/" + ConcatListFileName;
        string finalOutputRelPath = OutputRoot + "/" + storyId + "/" + FinalOutputFileName;

        // ----- Upstream contract hashes (16 hex chars each) -----
        string budgetHash     = HashHex16(BudgetContractContentOrDeferred(storyId, budgetRow));
        string storyboardHash = HashHex16(StoryboardContractContent(sbRow));
        string voiceHash      = HashHex16(VoiceContractContent(voiceRow));
        string motifHash      = HashHex16(MotifContractContent(motifRow));
        string rigHash        = HashHex16(RigContractContent(rigRow));
        string dispatchHash   = HashHex16(DispatchContractContent(storyId, shots));

        // ----- ffmpeg concat-demuxer argv canonical -----
        // ffmpeg -y -f concat -safe 0 -i {concat} -c copy {final}
        var argvTokens = new[]
        {
            FfmpegExe,
            "-y",
            "-f",     "concat",
            "-safe",  "0",
            "-i",     concatListRelPath,
            "-c",     "copy",
            finalOutputRelPath,
        };
        string ffmpegArgvCanonical = string.Join("|", argvTokens);

        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0}|story={1}|tier={2}|shots={3}|frames={4}|sec={5}|out={6}",
            Ns, storyId, tier, shots.Length,
            totalFrames,
            totalDurationSec.ToString("F2", CultureInfo.InvariantCulture),
            finalOutputRelPath);

        return new StoryOutputBundlePlan(
            StoryId:                   storyId,
            Tier:                      tier,
            ShotCount:                 shots.Length,
            Fps:                       fps,
            Width:                     width,
            Height:                    height,
            PerShotFrameCount:         perShotFrameCount,
            TotalFrames:               totalFrames,
            TotalDurationSec:          totalDurationSec,
            ToleranceSec:              toleranceSec,
            BudgetContractHashHex:     budgetHash,
            StoryboardContractHashHex: storyboardHash,
            VoiceContractHashHex:      voiceHash,
            MotifContractHashHex:      motifHash,
            RigContractHashHex:        rigHash,
            DispatchContractHashHex:   dispatchHash,
            PerShotInputRelPaths:      perShotInputPaths,
            ConcatListRelPath:         concatListRelPath,
            FinalOutputRelPath:        finalOutputRelPath,
            FfmpegArgvCanonical:       ffmpegArgvCanonical,
            Reason:                    reason);
    }

    // ───────────────────────────────────────────────────────────────
    // Concat-list (ffmpeg concat demuxer input file) — pure derivation
    // ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Build the deterministic ffmpeg concat-demuxer input file
    /// contents for one story: one `file '...'` line per shot in
    /// shotIndex order, LF-only, trailing LF. UTF-8 no BOM.
    /// </summary>
    public static string BuildConcatListContent(string storyId)
    {
        ArgumentNullException.ThrowIfNull(storyId);
        var plan = Plan(storyId);
        var sb = new StringBuilder();
        foreach (var p in plan.PerShotInputRelPaths)
            sb.Append("file '").Append(p).Append("'\n");
        return sb.ToString();
    }

    // ───────────────────────────────────────────────────────────────
    // Canonical upstream-contract content strings (hash inputs)
    // ───────────────────────────────────────────────────────────────

    public static string BudgetContractContent(TierRenderBudgetRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return string.Format(CultureInfo.InvariantCulture,
            "{0}|{1}|tier={2}|targetSec={3}|toleranceSec={4}",
            TierRenderBudgetMatrix.Ns, row.StoryId, row.Tier,
            row.TargetDurationSec.ToString("F6", CultureInfo.InvariantCulture),
            row.ToleranceSec.ToString("F6", CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Budget canonical for stories deferred by P2.1
    /// (DeferredStoryIds T10..T13). Deterministic sentinel per story.
    /// </summary>
    public static string BudgetContractContentOrDeferred(
        string storyId, TierRenderBudgetRow? row)
    {
        ArgumentNullException.ThrowIfNull(storyId);
        if (row is not null) return BudgetContractContent(row);
        return TierRenderBudgetMatrix.Ns + "|" + storyId + "|deferred";
    }

    /// <summary>
    /// Tier-derived default tolerance for stories without a P2.1
    /// budget row. Mirrors the per-tier band in P2.1 (A=2.0, B=3.0,
    /// C=4.0). Hard-throws on unknown tier.
    /// </summary>
    public static double DefaultToleranceForTier(string tier)
    {
        ArgumentNullException.ThrowIfNull(tier);
        return tier switch
        {
            TierRenderBudgetMatrix.TierA => 2.0,
            TierRenderBudgetMatrix.TierB => 3.0,
            TierRenderBudgetMatrix.TierC => 4.0,
            _ => throw new ArgumentOutOfRangeException(
                nameof(tier), Ns + "|unknown-tier|" + tier),
        };
    }

    public static string StoryboardContractContent(StoryboardShotRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return string.Format(CultureInfo.InvariantCulture,
            "{0}|{1}|tier={2}|beats={3}|shots={4}|actors={5}|cams={6}",
            StoryboardShotMatrix.Ns, row.StoryId, row.Tier,
            row.BeatCount, row.ShotCount,
            string.Join(",", row.ActorCast),
            string.Join(",", row.CameraCycle));
    }

    public static string VoiceContractContent(TeluguVoiceBeatBudgetRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return string.Format(CultureInfo.InvariantCulture,
            "{0}|{1}|tier={2}|beats={3}|totalSec={4}|perBeatSec={5}|perBeatTolSec={6}",
            TeluguVoiceBeatBudgetMatrix.Ns, row.StoryId, row.Tier,
            row.BeatCount,
            row.TotalTargetSec.ToString("F6", CultureInfo.InvariantCulture),
            row.PerBeatTargetSec.ToString("F6", CultureInfo.InvariantCulture),
            row.PerBeatToleranceSec.ToString("F6", CultureInfo.InvariantCulture));
    }

    public static string MotifContractContent(StoryMotifPaletteRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return string.Format(CultureInfo.InvariantCulture,
            "{0}|{1}|tier={2}|base={3}|perShot={4}",
            StoryMotifBindingMatrix.Ns, row.StoryId, row.Tier,
            row.BaseMotifId,
            string.Join(",", row.PerShotMotifIds));
    }

    public static string RigContractContent(StorySceneRigPaletteRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return string.Format(CultureInfo.InvariantCulture,
            "{0}|{1}|tier={2}|rig={3}|bones={4}|actors={5}|poses={6}",
            StorySceneRigBindingMatrix.Ns, row.StoryId, row.Tier,
            StorySceneRigBindingMatrix.RigName,
            StorySceneRigBindingMatrix.BoneCount,
            string.Join(",", row.PerShotActorIds),
            string.Join(",", row.PerShotPoseTags));
    }

    public static string DispatchContractContent(
        string storyId, ImmutableArray<BlenderShotDispatchPlan> shots)
    {
        ArgumentNullException.ThrowIfNull(storyId);
        if (shots.IsDefault) throw new ArgumentNullException(nameof(shots));
        var sb = new StringBuilder();
        sb.Append(BlenderShotDispatchMatrix.Ns).Append('|').Append(storyId);
        if (shots.Length > 0)
        {
            sb.Append("|fps=").Append(shots[0].Fps);
            sb.Append("|w=").Append(shots[0].Width);
            sb.Append("|h=").Append(shots[0].Height);
            sb.Append("|shots=").Append(shots.Length);
            sb.Append("|frames=").Append(shots.Sum(s => s.FrameCount));
            sb.Append("|seeds=").Append(string.Join(",", shots.Select(s => s.Seed.ToString(CultureInfo.InvariantCulture))));
            sb.Append("|outs=").Append(string.Join(",", shots.Select(s => s.OutputRelPath)));
            sb.Append("|argvHashes=").Append(string.Join(",", shots.Select(s => HashHex16(s.ArgvCanonical))));
        }
        return sb.ToString();
    }

    // ───────────────────────────────────────────────────────────────
    // Hash helper — first 16 hex chars of Blake2b-256
    // ───────────────────────────────────────────────────────────────

    /// <summary>First 16 hex chars (64 bits) of Blake2b-256 over UTF-8.</summary>
    public static string HashHex16(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var bytes = Encoding.UTF8.GetBytes(content);
        var hash  = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest)[..HashPrefixHexChars];
    }
}
