// Bharat Five-Tier Local Cinematic Epic — Editor Agent (Cinema-OS innovation).
//
// World-first primitive: every reel produced by the OS is machine-validated
// for continuity & casting integrity *before* the render burns minutes. This
// is the autonomous "Editor" role — what an experienced human editor would
// catch in a first watch (e.g. T05 podcast: ♂ portraits + ♀ narrator voice),
// asserted by code in <2 seconds with zero model calls.
//
// Surface:
//
//     var report = EditorAgent.Gate(plan, beatVoice);
//     if (!report.Pass) throw new EditorAgentGateException(report);
//
// Where `beatVoice` returns the (speaker, preset) tuple per beat index. For
// single-speaker reels, a constant function is fine.
//
// Rules implemented:
//   * R01 GenderLock   — speaker portrait gender ≡ voice preset gender.
//                        (KAN-53)
//   * R02 TwoSpeaker   — multi-speaker reels carry distinct portraits and a
//                        consistent assignment across beats. (KAN-55)
//
// Future rules (tracked separately under KAN-52):
//   * Visual lock across beats for a single character
//   * Moderation pre-flight (self-harm / real-person / national-emblem)
//   * Beat coverage (duration × pace ≈ target)
//
// Tracked as KAN-52 (epic) → KAN-53 / KAN-54 / KAN-55 (rules + host).

using System.Text.RegularExpressions;

namespace IntegrationTests.FiveTier;

/// <summary>Severity of a single rule finding.</summary>
internal enum EditorSeverity { Warning, Fail }

/// <summary>One rule outcome for one beat (or whole-plan, when Beat is null).</summary>
internal sealed record EditorFinding(
    string Rule,
    EditorSeverity Severity,
    int? Beat,
    string Detail,
    string Remediation);

/// <summary>Aggregate report from <see cref="EditorAgent.Gate"/>.</summary>
internal sealed record EditorReport(bool Pass, IReadOnlyList<EditorFinding> Findings)
{
    public string ToHumanString()
    {
        if (Pass && Findings.Count == 0) return "EditorAgent: all rules green.";
        var lines = new List<string>(Findings.Count + 1)
        {
            Pass
                ? "EditorAgent: PASS with warnings:"
                : "EditorAgent: FAIL — render blocked:"
        };
        foreach (var f in Findings)
        {
            var beatLabel = f.Beat is null ? "plan" : $"beat[{f.Beat}]";
            lines.Add($"  [{f.Severity}] {f.Rule} ({beatLabel}): {f.Detail} → {f.Remediation}");
        }
        return string.Join('\n', lines);
    }
}

/// <summary>Thrown when the gate has at least one Fail finding.</summary>
internal sealed class EditorAgentGateException : Exception
{
    public EditorReport Report { get; }
    public EditorAgentGateException(EditorReport report)
        : base(report.ToHumanString()) => Report = report;
}

/// <summary>
/// Pre-render continuity gate. Pure CPU heuristics — no model calls, no I/O.
/// Designed to run in &lt;100 ms for a 10-beat plan so it costs nothing to
/// invoke before every render.
/// </summary>
internal static class EditorAgent
{
    // ---------- Speaker → gender map (Sarvam preset catalogue) ------------
    // Mirrors src/VoiceService/Controllers/FirstMovieVoiceController.cs.
    // 'Unknown' = preset gender not declared; rule treats as "skip with warning".
    private enum Gender { Male, Female, Unknown }

    private static readonly Dictionary<string, Gender> SpeakerGender =
        new(StringComparer.OrdinalIgnoreCase)
        {
            // Tier A / B canonical presets
            ["narrator"] = Gender.Female,   // arya
            ["krishna"]  = Gender.Male,     // abhilash
            ["arjuna"]   = Gender.Male,     // hitesh
        };

    // ---------- Public API -----------------------------------------------

    /// <summary>
    /// Run the gate over a beat plan and a beat→voice dispatcher. Returns a
    /// report; never throws. Callers decide whether to treat findings as fatal
    /// (the Tier B tests do, via <see cref="GateOrThrow"/>).
    /// </summary>
    public static EditorReport Gate(
        TierABeatPlan plan,
        Func<int, (string Speaker, SarvamVoiceHelper.VoicePreset Preset)> beatVoice,
        bool forceGenderLock = false,
        bool bypassPortraitRules = false)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(beatVoice);

        var findings = new List<EditorFinding>();

        // Resolve the per-beat speaker once so we can reason about both
        // the gender-lock (per beat) and the two-speaker shape (whole plan).
        var assignments = new (string Speaker, SarvamVoiceHelper.VoicePreset Preset)[plan.Beats.Count];
        for (int i = 0; i < plan.Beats.Count; i++) assignments[i] = beatVoice(i);

        // KAN-62: Tier C reels render via rigged .blend files, not gpt-image
        // portraits. The Cinematic3D dispatcher enforces speaker→rig 1:1 at
        // the orchestrator boundary (a krishna voice always drives the krishna
        // rig blend; arjuna always drives arjuna). The plan-level R01/R02
        // portrait gates assume a 2D parallax pipeline where the LLM-written
        // "Visual" string IS the on-screen face — that assumption does not
        // hold for Tier C, so we let callers bypass them. Post-render audits
        // (R03/R04/R04b/R05) still run unconditionally on artefacts.
        if (!bypassPortraitRules)
        {
            // R01 GenderLock only auto-applies in multi-speaker (in-character)
            // mode. Single-speaker reels are narration — the narrator is an
            // omniscient voice and is not depicted in the beat visuals (T04/T06
            // narrate about Drona, Krishna, Mauryan kings, etc. with a female
            // narrator — that is correct, not a defect).
            var distinctSpeakers = assignments
                .Select(a => a.Speaker)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();
            if (distinctSpeakers > 1 || forceGenderLock)
                ApplyGenderLockRule(plan, assignments, findings);

            ApplyTwoSpeakerRule(plan, assignments, findings);
        }

        var fail = findings.Any(f => f.Severity == EditorSeverity.Fail);
        return new EditorReport(Pass: !fail, Findings: findings);
    }

    /// <summary>Convenience: run the gate and throw on Fail.</summary>
    public static EditorReport GateOrThrow(
        TierABeatPlan plan,
        Func<int, (string Speaker, SarvamVoiceHelper.VoicePreset Preset)> beatVoice,
        bool forceGenderLock = false,
        bool bypassPortraitRules = false)
    {
        var report = Gate(plan, beatVoice, forceGenderLock, bypassPortraitRules);
        if (!report.Pass) throw new EditorAgentGateException(report);
        return report;
    }

    // ---------- V2 · R03 FreshnessAudit (KAN-57/58) ---------------------
    //
    // Post-render disk audit. The plan-time gate cannot detect artefact-level
    // corruption — e.g. a stale `shots/{beatId}.mp4` from a prior speaker that
    // survives the orchestrator's `File.Exists` cache and gets concatenated
    // into the final mp4 with the wrong audio muxed in. The defect that
    // shipped T05 v2 with ♀ audio despite ♂ wavs on disk.
    //
    // V3 · R04 SourceVoiceGender (this file, optional) — the world-first
    // primitive: if a per-beat speaker is provided, run the
    // `WavGenderClassifier` (autocorrelation F0 estimator) over each
    // `voice/{beatId}.wav` and assert the audible gender matches the speaker
    // map. Defends against an upstream Sarvam preset regression even if R03
    // is green and the sidecar guard is healthy.
    //
    // Invariants asserted (deterministic, no model calls, runs in ms):
    //   R03 —
    //   * For every beat: `shots/{beatId}.mp4` was written AFTER its source
    //     `voice/{beatId}.wav` (within 1 s tolerance for fs granularity).
    //   * The final `{testId}.mp4` was written AFTER every shot.
    //   R04 (when beatSpeaker is provided) —
    //   * For every beat with a known-gender speaker: classified F0 of
    //     `voice/{beatId}.wav` falls in the expected gender's pitch band.

    /// <summary>Public read of the speaker→gender map. Returns Unknown for unmapped speakers.</summary>
    internal static string SpeakerGenderLabel(string speaker) =>
        SpeakerGender.TryGetValue(speaker, out var g) ? g.ToString() : Gender.Unknown.ToString();

    /// <summary>
    /// Run the post-render audit and return the report. Never throws;
    /// callers can call <see cref="PostRenderAuditOrThrow"/> for fail-fast
    /// behaviour. <paramref name="hostOutputRoot"/> is the orchestrator's
    /// host-side output directory (typically
    /// <c>TierAEnvironment.HostOutputRoot</c>). When
    /// <paramref name="beatSpeaker"/> is non-null, R04 SourceVoiceGender
    /// also fires — the wav at <c>voice/{beatId}.wav</c> is F0-classified and
    /// asserted against the speaker's mapped gender. When BOTH
    /// <paramref name="beatSpeaker"/> AND <paramref name="beatDurationsSec"/>
    /// are supplied, R04b MuxedSegmentGender fires — each beat's audio slice
    /// is extracted from the final mp4 and re-classified, catching wrong-
    /// slot concat bugs that R04 alone misses. When
    /// <paramref name="beatDurationsSec"/> is supplied AND
    /// <paramref name="actualDurationSec"/> is positive, R05 PlanCoverage
    /// asserts |actual - sum(planned)| ≤ 4 s.
    /// </summary>
    public static EditorReport PostRenderAudit(
        string testId, int beatCount, string hostOutputRoot,
        Func<int, string>? beatSpeaker = null,
        IReadOnlyList<double>? beatDurationsSec = null,
        double actualDurationSec = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(testId);
        ArgumentException.ThrowIfNullOrWhiteSpace(hostOutputRoot);
        if (beatCount <= 0) throw new ArgumentOutOfRangeException(nameof(beatCount));

        var findings = new List<EditorFinding>();
        var voiceDir = Path.Combine(hostOutputRoot, "voice");
        var shotsDir = Path.Combine(hostOutputRoot, "shots");
        var finalMp4 = Path.Combine(hostOutputRoot, $"{testId}.mp4");

        // 1 s tolerance — Windows fs timestamp granularity + ffmpeg writing
        // the shot in the same wall-second as the wav is fine.
        var tolerance = TimeSpan.FromSeconds(1);

        DateTime latestShot = DateTime.MinValue;
        for (int i = 1; i <= beatCount; i++)
        {
            var beatId = $"{testId}_b{i:D2}";
            var wav = new FileInfo(Path.Combine(voiceDir, $"{beatId}.wav"));
            var shot = new FileInfo(Path.Combine(shotsDir, $"{beatId}.mp4"));

            if (!wav.Exists)
            {
                findings.Add(new EditorFinding(
                    Rule: "R03 FreshnessAudit",
                    Severity: EditorSeverity.Fail,
                    Beat: i - 1,
                    Detail: $"voice wav missing on disk: {wav.FullName}",
                    Remediation: "ensure TierBAssetStager ran and produced the wav before render"));
                continue;
            }
            if (!shot.Exists)
            {
                findings.Add(new EditorFinding(
                    Rule: "R03 FreshnessAudit",
                    Severity: EditorSeverity.Fail,
                    Beat: i - 1,
                    Detail: $"shot mp4 missing on disk: {shot.FullName}",
                    Remediation: "orchestrator did not produce a shot for this beat — check render logs"));
                continue;
            }

            if (shot.LastWriteTimeUtc + tolerance < wav.LastWriteTimeUtc)
            {
                findings.Add(new EditorFinding(
                    Rule: "R03 FreshnessAudit",
                    Severity: EditorSeverity.Fail,
                    Beat: i - 1,
                    Detail: $"stale shot: shots/{beatId}.mp4 (wrote {shot.LastWriteTimeUtc:O}) " +
                            $"is older than voice/{beatId}.wav (wrote {wav.LastWriteTimeUtc:O}) — " +
                            $"the orchestrator reused a prior render and concat would mux wrong audio",
                    Remediation: $"delete shots/{beatId}.mp4 (and parallax/{beatId}.silent.mp4 if present) and re-run; " +
                                 "the TierBAssetStager sidecar guard should have caught this — check samples/tier-b/.cache/"));
            }

            if (shot.LastWriteTimeUtc > latestShot) latestShot = shot.LastWriteTimeUtc;

            // R04 SourceVoiceGender — only fires when caller passes the
            // per-beat speaker dispatcher. Classify the actual audio content
            // and assert it matches the speaker map.
            if (beatSpeaker is not null)
            {
                var speaker = beatSpeaker(i - 1);
                if (!SpeakerGender.TryGetValue(speaker, out var expected) || expected == Gender.Unknown)
                {
                    findings.Add(new EditorFinding(
                        Rule: "R04 SourceVoiceGender",
                        Severity: EditorSeverity.Warning,
                        Beat: i - 1,
                        Detail: $"speaker '{speaker}' has no declared gender — cannot classify",
                        Remediation: $"add '{speaker}' to EditorAgent.SpeakerGender map"));
                }
                else
                {
                    AudioGenderResult cls;
                    try { cls = WavGenderClassifier.Classify(wav.FullName); }
                    catch (Exception ex)
                    {
                        findings.Add(new EditorFinding(
                            Rule: "R04 SourceVoiceGender",
                            Severity: EditorSeverity.Warning,
                            Beat: i - 1,
                            Detail: $"could not classify {wav.Name}: {ex.Message}",
                            Remediation: "verify the wav is canonical Sarvam output (22 050 Hz, mono, 16-bit PCM)"));
                        continue;
                    }

                    var classified = cls.Gender switch
                    {
                        AudioGender.Male    => Gender.Male,
                        AudioGender.Female  => Gender.Female,
                        _                   => Gender.Unknown,
                    };
                    if (classified == Gender.Unknown)
                    {
                        findings.Add(new EditorFinding(
                            Rule: "R04 SourceVoiceGender",
                            Severity: EditorSeverity.Warning,
                            Beat: i - 1,
                            Detail: $"speaker '{speaker}' expected {expected}, classifier inconclusive ({cls.Detail})",
                            Remediation: "re-listen manually — short or low-energy clip may not contain enough voiced frames"));
                    }
                    else if (classified != expected)
                    {
                        findings.Add(new EditorFinding(
                            Rule: "R04 SourceVoiceGender",
                            Severity: EditorSeverity.Fail,
                            Beat: i - 1,
                            Detail: $"speaker '{speaker}' expected {expected} but voice/{beatId}.wav is {classified} ({cls.Detail})",
                            Remediation: $"VoiceService delivered wrong preset for '{speaker}' — " +
                                          "check FirstMovieVoiceController.SarvamSpeakerMap and the request path"));
                    }
                }
            }
        }

        var final = new FileInfo(finalMp4);
        if (!final.Exists)
        {
            findings.Add(new EditorFinding(
                Rule: "R03 FreshnessAudit",
                Severity: EditorSeverity.Fail,
                Beat: null,
                Detail: $"final mp4 missing on disk: {final.FullName}",
                Remediation: "render reported success but no file at expected path — verify FIRSTMOVIE_OUTPUT_PATH bind mount"));
        }
        else if (latestShot != DateTime.MinValue &&
                 final.LastWriteTimeUtc + tolerance < latestShot)
        {
            findings.Add(new EditorFinding(
                Rule: "R03 FreshnessAudit",
                Severity: EditorSeverity.Fail,
                Beat: null,
                Detail: $"stale final mp4: {testId}.mp4 (wrote {final.LastWriteTimeUtc:O}) " +
                        $"is older than the newest shot ({latestShot:O}) — concat was skipped",
                Remediation: $"delete {finalMp4} and re-run so the orchestrator re-concats fresh shots"));
        }

        var fail = findings.Any(f => f.Severity == EditorSeverity.Fail);
        if (fail)
            return new EditorReport(Pass: false, Findings: findings);

        // R04b MuxedSegmentGender — only fires when caller supplied both the
        // per-beat speaker dispatcher AND per-beat durations, AND the final
        // mp4 is on disk. Extract each beat's audio slice from the final mp4
        // and re-classify against the speaker map. Catches the regression
        // class "right wav, wrong slot" that R04 alone cannot see.
        if (beatSpeaker is not null && beatDurationsSec is not null && final.Exists)
        {
            ApplyMuxedSegmentGenderRule(
                testId, beatCount, hostOutputRoot, finalMp4,
                beatSpeaker, beatDurationsSec, findings);
        }

        // R05 PlanCoverage — actual mp4 duration must match the sum of
        // planned beat durations within ±4 s (same tolerance the Tier B
        // tests already use against their target).
        if (beatDurationsSec is not null && actualDurationSec > 0)
        {
            var planned = beatDurationsSec.Sum();
            var diff = Math.Abs(planned - actualDurationSec);
            if (diff > 4.0)
            {
                findings.Add(new EditorFinding(
                    Rule: "R05 PlanCoverage",
                    Severity: EditorSeverity.Fail,
                    Beat: null,
                    Detail: $"actual mp4 duration {actualDurationSec:F2}s differs from " +
                            $"planned {planned:F2}s by {diff:F2}s (tolerance ±4s) — " +
                            "some beats may have been dropped, double-counted, or padded",
                    Remediation: "check the orchestrator concat list and per-beat shot durations"));
            }
        }

        fail = findings.Any(f => f.Severity == EditorSeverity.Fail);
        return new EditorReport(Pass: !fail, Findings: findings);
    }

    // ---------- R04b MuxedSegmentGender (KAN-60) -------------------------

    private static void ApplyMuxedSegmentGenderRule(
        string testId, int beatCount, string hostOutputRoot, string finalMp4,
        Func<int, string> beatSpeaker, IReadOnlyList<double> beatDurationsSec,
        List<EditorFinding> findings)
    {
        // Stage extracted slices under <hostOutputRoot>/audit/<testId>/.
        // Kept on disk after the audit so an operator can spot-listen to
        // the exact slice the gate classified.
        var auditDir = Path.Combine(hostOutputRoot, "audit", testId);
        Directory.CreateDirectory(auditDir);

        if (beatDurationsSec.Count != beatCount)
        {
            findings.Add(new EditorFinding(
                Rule: "R04b MuxedSegmentGender",
                Severity: EditorSeverity.Warning,
                Beat: null,
                Detail: $"beatDurationsSec has {beatDurationsSec.Count} entries but beatCount={beatCount}; skipping rule",
                Remediation: "caller must pass exactly one duration per beat"));
            return;
        }

        double cursor = 0;
        for (int i = 0; i < beatCount; i++)
        {
            var dur = beatDurationsSec[i];
            var startSec = cursor;
            cursor += dur;

            var speaker = beatSpeaker(i);
            if (!SpeakerGender.TryGetValue(speaker, out var expected) || expected == Gender.Unknown)
                continue; // R04 already warned about unmapped speakers; don't double-warn here

            // Trim 200 ms from each end so we're inside the beat's voice
            // (avoids capturing the cross-fade or hard cut at the boundary).
            const double trim = 0.20;
            var sliceStart = startSec + trim;
            var sliceDur = Math.Max(0.5, dur - 2 * trim);

            var beatId = $"{testId}_b{i + 1:D2}";
            var outWav = Path.Combine(auditDir, $"{beatId}.muxed.wav");
            if (!MuxedAudioExtractor.TryExtract(finalMp4, sliceStart, sliceDur, outWav, out var err))
            {
                findings.Add(new EditorFinding(
                    Rule: "R04b MuxedSegmentGender",
                    Severity: EditorSeverity.Warning,
                    Beat: i,
                    Detail: $"could not extract muxed slice for {beatId}: {err}",
                    Remediation: "set FFMPEG_PATH or add ffmpeg to PATH; on CI, this rule degrades to a warning by design"));
                continue;
            }

            AudioGenderResult cls;
            try { cls = WavGenderClassifier.Classify(outWav); }
            catch (Exception ex)
            {
                findings.Add(new EditorFinding(
                    Rule: "R04b MuxedSegmentGender",
                    Severity: EditorSeverity.Warning,
                    Beat: i,
                    Detail: $"could not classify extracted slice for {beatId}: {ex.Message}",
                    Remediation: "verify ffmpeg produced canonical 22050 Hz mono 16-bit PCM"));
                continue;
            }

            var classified = cls.Gender switch
            {
                AudioGender.Male    => Gender.Male,
                AudioGender.Female  => Gender.Female,
                _                   => Gender.Unknown,
            };
            if (classified == Gender.Unknown)
            {
                findings.Add(new EditorFinding(
                    Rule: "R04b MuxedSegmentGender",
                    Severity: EditorSeverity.Warning,
                    Beat: i,
                    Detail: $"speaker '{speaker}' expected {expected}, muxed-slice classifier inconclusive ({cls.Detail})",
                    Remediation: $"re-listen manually to audit/{testId}/{beatId}.muxed.wav"));
            }
            else if (classified != expected)
            {
                findings.Add(new EditorFinding(
                    Rule: "R04b MuxedSegmentGender",
                    Severity: EditorSeverity.Fail,
                    Beat: i,
                    Detail: $"final mp4 slice [{sliceStart:F2}-{sliceStart + sliceDur:F2}]s (beat {beatId}, expected '{speaker}'={expected}) is {classified} ({cls.Detail})",
                    Remediation: $"orchestrator muxed wrong audio into beat {i}'s slot — audit slice saved at audit/{testId}/{beatId}.muxed.wav"));
            }
        }
    }

    /// <summary>Convenience: run the post-render audit and throw on Fail.</summary>
    public static EditorReport PostRenderAuditOrThrow(
        string testId, int beatCount, string hostOutputRoot,
        Func<int, string>? beatSpeaker = null,
        IReadOnlyList<double>? beatDurationsSec = null,
        double actualDurationSec = 0)
    {
        var report = PostRenderAudit(testId, beatCount, hostOutputRoot,
            beatSpeaker, beatDurationsSec, actualDurationSec);
        if (!report.Pass) throw new EditorAgentGateException(report);
        return report;
    }

    // ---------- R01 GenderLock (KAN-53) ----------------------------------

    private static void ApplyGenderLockRule(
        TierABeatPlan plan,
        (string Speaker, SarvamVoiceHelper.VoicePreset Preset)[] assignments,
        List<EditorFinding> findings)
    {
        for (int i = 0; i < plan.Beats.Count; i++)
        {
            var speaker = assignments[i].Speaker;
            var voiceGender = SpeakerGender.TryGetValue(speaker, out var g) ? g : Gender.Unknown;

            if (voiceGender == Gender.Unknown)
            {
                findings.Add(new EditorFinding(
                    Rule: "R01 GenderLock",
                    Severity: EditorSeverity.Warning,
                    Beat: i,
                    Detail: $"speaker '{speaker}' has no declared gender in the preset table",
                    Remediation: $"add '{speaker}' to EditorAgent.SpeakerGender map"));
                continue;
            }

            var portraitGender = ClassifyPortraitGender(plan.Beats[i].Visual);
            if (portraitGender == Gender.Unknown)
            {
                // Ambiguous portrait — warn so a human can review the prompt,
                // but don't block the render (legacy beats may be scenery only).
                findings.Add(new EditorFinding(
                    Rule: "R01 GenderLock",
                    Severity: EditorSeverity.Warning,
                    Beat: i,
                    Detail: $"portrait prompt has no gender keyword; speaker '{speaker}' is {voiceGender}",
                    Remediation: "add an explicit male/female/man/woman/elder/young keyword to the visual prompt, or accept the warning if the beat is scenery-only"));
                continue;
            }

            if (portraitGender != voiceGender)
            {
                findings.Add(new EditorFinding(
                    Rule: "R01 GenderLock",
                    Severity: EditorSeverity.Fail,
                    Beat: i,
                    Detail: $"speaker '{speaker}' is {voiceGender} but portrait reads as {portraitGender}",
                    Remediation: $"either change speaker preset to a {portraitGender} voice, or rewrite the portrait prompt to depict a {voiceGender} character"));
            }
        }
    }

    /// <summary>Classify a portrait prompt as Male / Female / Unknown.</summary>
    /// <remarks>
    /// Heuristic only — deliberately strict on positive matches and silent on
    /// scenery. We use word-boundary regex so 'mantra' and 'human' don't trip
    /// the male path; 'female' is checked before 'male' so the female pattern
    /// wins inside the substring 'fe-male'.
    /// </remarks>
    private static Gender ClassifyPortraitGender(string? visual)
    {
        if (string.IsNullOrWhiteSpace(visual)) return Gender.Unknown;
        var v = visual.ToLowerInvariant();

        bool female = MatchesAny(v, FemaleKeywords);
        bool male   = MatchesAny(v, MaleKeywords);

        return (female, male) switch
        {
            (true,  false) => Gender.Female,
            (false, true)  => Gender.Male,
            _              => Gender.Unknown, // ambiguous (both hit) or neither
        };
    }

    // Strict word-boundary keyword sets. Keep these tight — false positives
    // from generic words (e.g. 'human') are worse than the occasional miss.
    private static readonly string[] MaleKeywords =
    {
        "male", "man", "men", "boy", "boys", "father", "son", "uncle",
        "elder", "scholar", "sage", "guru", "warrior", "monk", "swami",
        "beard", "bearded", "moustache",
        "host (?=he|him|his)?",
    };

    private static readonly string[] FemaleKeywords =
    {
        "female", "woman", "women", "girl", "girls", "lady", "ladies",
        "mother", "daughter", "aunt", "sister", "queen", "princess",
        "devi", "goddess", "nun",
        "saree", "sari", "lehenga", "dupatta",
        "host (?=she|her|hers)?",
    };

    private static bool MatchesAny(string haystack, string[] keywords)
    {
        foreach (var k in keywords)
        {
            // \b word boundary — catches 'man' but not 'mantra'/'human'.
            if (Regex.IsMatch(haystack, $@"\b{k}\b", RegexOptions.IgnoreCase))
                return true;
        }
        return false;
    }

    // ---------- R02 TwoSpeaker (KAN-55) ----------------------------------

    private static void ApplyTwoSpeakerRule(
        TierABeatPlan plan,
        (string Speaker, SarvamVoiceHelper.VoicePreset Preset)[] assignments,
        List<EditorFinding> findings)
    {
        var speakers = assignments
            .Select(a => a.Speaker)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (speakers.Count <= 1) return; // single-speaker reel — rule does not apply

        if (speakers.Count > 2)
        {
            findings.Add(new EditorFinding(
                Rule: "R02 TwoSpeaker",
                Severity: EditorSeverity.Fail,
                Beat: null,
                Detail: $"multi-speaker reel has {speakers.Count} distinct speakers ({string.Join(", ", speakers)}); only host+guest are supported today",
                Remediation: "collapse the dispatcher to two speakers, or wait for the multi-host extension (future KAN epic)"));
            return;
        }

        // Exactly two speakers — now check the visual side.
        // Group portraits per speaker; each speaker must keep ONE distinct
        // portrait across all of its beats, and the two portraits must differ.
        var portraitsBySpeaker = assignments
            .Select((a, i) => (a.Speaker, Visual: plan.Beats[i].Visual ?? string.Empty))
            .GroupBy(t => t.Speaker, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.Select(t => t.Visual).ToList(),
                StringComparer.OrdinalIgnoreCase);

        foreach (var (speaker, portraits) in portraitsBySpeaker)
        {
            var distinct = portraits.Distinct(StringComparer.Ordinal).ToList();
            if (distinct.Count > 1)
            {
                findings.Add(new EditorFinding(
                    Rule: "R02 TwoSpeaker",
                    Severity: EditorSeverity.Fail,
                    Beat: null,
                    Detail: $"speaker '{speaker}' uses {distinct.Count} different portraits across its beats",
                    Remediation: $"lock '{speaker}' to a single portrait prompt across all of its beats (visual lock — see T05_Podcast_Reel_Test for the pattern)"));
            }
        }

        // Distinct-portraits-per-speaker rule: the host portrait and the guest
        // portrait must not be the same string. (Same wording = same gpt-image
        // cache key = same face on screen, which collapses the conversation.)
        var hostPortrait  = portraitsBySpeaker[speakers[0]].FirstOrDefault();
        var guestPortrait = portraitsBySpeaker[speakers[1]].FirstOrDefault();
        if (!string.IsNullOrEmpty(hostPortrait) &&
            string.Equals(hostPortrait, guestPortrait, StringComparison.Ordinal))
        {
            findings.Add(new EditorFinding(
                Rule: "R02 TwoSpeaker",
                Severity: EditorSeverity.Fail,
                Beat: null,
                Detail: $"speakers '{speakers[0]}' and '{speakers[1]}' share the same portrait prompt",
                Remediation: "give each speaker a distinct portrait prompt so the gpt-image cache keys differ and the two faces actually differ on screen"));
        }
    }
}
