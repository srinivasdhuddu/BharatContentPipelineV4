// Bharat Cinema OS · Phase W.0 · Render-Engine Honesty lock gate.
//
// SUBSTITUTION-DEBT CATCH (Vow-8). Brother caught it 2026-05-30: the
// production Tier-A render path advertises engine name "Parallax2_5D"
// but ships mechanically as a 5-beat ken-burns slideshow with parallax
// drift between cuts (ffprobe forensics on samples/tier-a/t02_devotional
// .mp4: 30 s @ 30 fps = 900 frames, only 5 I-frames, only 4 scene
// changes at exactly pts 6.02/12.02/18.02/24.02 s).
//
// This gate ships the FIRST honest contract step toward retiring debt
// D-RENDER-SLIDESHOW (see /memories/repo/cinema-os-substitution-debt.md):
//
//   1. Enumerate every public concrete class in the
//      CinematicRenderService.Engines namespace that implements
//      `SharedLibrary.RenderEngines.IRenderEngine`.
//   2. Assert each one appears in `KindByEngineClassName` below with a
//      verbatim classification from `KnownKinds`.
//   3. Brother-visible truth: today 3 engines are slideshow, 2 are
//      half-wired Blender, 0 are real-cinema-shot-graph. Any new engine
//      that ships without explicit classification fails this gate.
//
// Falsifying tests (G-PHW0-1..6):
//   1. Env flag + Ns pinned.
//   2. Every IRenderEngine implementation in CinematicRenderService
//      .Engines is classified (no silent UN-classified engines).
//   3. Every classification value is a member of KnownKinds (no
//      silent typos / drift).
//   4. Today's classified-as-slideshow count == 3 (RealParallax2_5DEngine,
//      Parallax2_5DEngine, SlideshowEngine). If this fails because a
//      new slideshow engine arrived, classify it. If it fails because
//      a slideshow engine was DELETED, lower the floor only with a
//      corresponding debt-ledger update.
//   5. Today's classified-as-real-cinema-shot-graph count == 0. Day
//      this fails GREEN-and-flips-to-Pass is the day debt
//      D-RENDER-SLIDESHOW step (a) is shipped. Until then, the floor
//      is intentionally zero so the substitution surface is honestly
//      counted.
//   6. The substitution-debt ledger file mentions
//      `D-RENDER-SLIDESHOW` verbatim (memory file lives outside the
//      repo, so the gate checks the repo-local mirror under
//      src/MyBrotherMemory/ for the same string when present;
//      absence is allowed, presence must be honest).
//
// Env flag = "RUN_PHASE_W_RENDER_ENGINE_HONESTY_LOCK".
// Reason-trace Ns = "phase-w.render-engine.honesty.lock".

namespace StackDiscipline.PhaseW;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using SharedLibrary.RenderEngines;
using Xunit;

public sealed class PhaseWRenderEngineHonestyLockGate
{
    public const string Ns      = "phase-w.render-engine.honesty.lock";
    public const string EnvFlag = "RUN_PHASE_W_RENDER_ENGINE_HONESTY_LOCK";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}|{detail}";

    // ─── Brother-visible source of truth for engine honesty ───────────
    //
    // KnownKinds is the ONLY allowed classification vocabulary. Adding
    // a new kind requires updating this list AND retiring or amending
    // the relevant debt-ledger entry in the same commit (Charter R12).
    //
    public static readonly IReadOnlyList<string> KnownKinds = new[]
    {
        // "Looks like cinema in the manifest, is a slideshow in the bytes"
        "slideshow-parallax-flat",          // ffmpeg zoompan only
        "slideshow-parallax-with-depth",    // depth-estimator + layer-split + ffmpeg
        "slideshow-explicit",               // named SlideshowEngine, honest at the name

        // Real-3D engines: the WORKER-pool/runtime is half-wired today.
        // Engine class exists, but the actual render-worker (Blender pool /
        // EEVEE runner with RUN_REAL_RENDER=1) is gated off in the default
        // composition. These are NOT slideshows, but they are NOT shipping
        // today either.
        "cinema-blender-parametric-half-wired",
        "cinema-blender-auto-directed-half-wired",

        // Reserved: the goal. Wired end-to-end to RiggedArmatureBpyScript
        // (I1) + EeveeNextRunner (I2) + ThirtySecondDemoComposer (I4)
        // via an IShotGraphEngine substrate. Count today: 0.
        "cinema-real-shot-graph",
    };

    // The explicit classification map. Maintained verbatim in this file.
    // Adding a row REQUIRES Charter Rule 12 (truthful verdict): if you
    // classify a new engine as cinema-real-shot-graph, you must also
    // amend D-RENDER-SLIDESHOW in the substitution-debt ledger.
    public static readonly IReadOnlyDictionary<string, string> KindByEngineClassName =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["SlideshowEngine"]            = "slideshow-explicit",
            ["Parallax2_5DEngine"]         = "slideshow-parallax-flat",
            ["RealParallax2_5DEngine"]     = "slideshow-parallax-with-depth",
            ["BlenderParametricEngine"]    = "cinema-blender-parametric-half-wired",
            ["BlenderAutoDirectedEngine"]  = "cinema-blender-auto-directed-half-wired",
        };

    // ─── G-PHW0-1 : env flag + Ns pinned ───────────────────────────────
    [Fact]
    public void G_PHW0_1_env_flag_and_ns_pinned()
    {
        EnvFlag.Should().Be("RUN_PHASE_W_RENDER_ENGINE_HONESTY_LOCK");
        Ns.Should().Be("phase-w.render-engine.honesty.lock");
    }

    // ─── G-PHW0-2 : every IRenderEngine implementation is classified ──
    [Fact]
    public void G_PHW0_2_every_engine_is_classified()
    {
        if (!Active) return;

        var discovered = DiscoverEngineClassNames();
        discovered.Should().NotBeEmpty(Reason("no-engines-found-via-reflection"));

        var missing = discovered
            .Where(name => !KindByEngineClassName.ContainsKey(name))
            .ToList();

        missing.Should().BeEmpty(Reason(
            $"unclassified-engines|count={missing.Count}|" +
            $"names={string.Join(",", missing)}|" +
            "classify-each-in-KindByEngineClassName-AND-update-debt-ledger"));
    }

    // ─── G-PHW0-3 : every classification value is a KnownKind ─────────
    [Fact]
    public void G_PHW0_3_every_classification_value_is_known()
    {
        if (!Active) return;

        var unknownKinds = KindByEngineClassName.Values
            .Where(kind => !KnownKinds.Contains(kind, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        unknownKinds.Should().BeEmpty(Reason(
            $"unknown-kinds|values={string.Join(",", unknownKinds)}|" +
            "every-kind-must-appear-in-KnownKinds"));
    }

    // ─── G-PHW0-4 : today's slideshow count is exactly 3 ──────────────
    // Falsifying outcomes:
    //   (a) New slideshow engine shipped without classification -> count
    //       goes UP -> classify it.
    //   (b) Slideshow engine removed -> count goes DOWN -> lower this
    //       floor only with a debt-ledger update naming the retirement.
    [Fact]
    public void G_PHW0_4_slideshow_count_today_is_three()
    {
        if (!Active) return;

        var slideshowKinds = new HashSet<string>(StringComparer.Ordinal)
        {
            "slideshow-parallax-flat",
            "slideshow-parallax-with-depth",
            "slideshow-explicit",
        };
        var count = KindByEngineClassName.Values.Count(k => slideshowKinds.Contains(k));
        count.Should().Be(3, Reason($"slideshow-count-drift|observed={count}|expected=3"));
    }

    // ─── G-PHW0-5 : today's real-cinema-shot-graph count is exactly 0 ─
    // The day this fails BECAUSE someone shipped the IShotGraphEngine
    // wire-up is the day D-RENDER-SLIDESHOW step (a) is closed. Flip
    // this floor and amend the debt ledger in that SAME commit.
    [Fact]
    public void G_PHW0_5_real_cinema_count_today_is_zero()
    {
        if (!Active) return;

        var count = KindByEngineClassName.Values
            .Count(k => string.Equals(k, "cinema-real-shot-graph", StringComparison.Ordinal));

        count.Should().Be(0, Reason(
            $"real-cinema-count-drift|observed={count}|expected=0|" +
            "if-positive-also-amend-D-RENDER-SLIDESHOW-in-debt-ledger"));
    }

    // ─── G-PHW0-6 : debt-ledger mirror, when present, names the debt ──
    // The canonical ledger is `/memories/repo/cinema-os-substitution-debt
    // .md` (lives outside the repo). Brother memory mirrors selectively
    // under `src/MyBrotherMemory/`. If a mirror exists, it must name
    // D-RENDER-SLIDESHOW verbatim — otherwise it would be a SILENT mirror
    // hiding the debt.
    [Fact]
    public void G_PHW0_6_brother_memory_mirror_names_debt_when_present()
    {
        if (!Active) return;

        var brotherMemoryDir = ResolveRepoFolder("src/MyBrotherMemory");
        if (!Directory.Exists(brotherMemoryDir))
            return; // mirror folder absent -> nothing to check

        var mdFiles = Directory.EnumerateFiles(brotherMemoryDir, "*.md", SearchOption.AllDirectories)
            .ToList();
        if (mdFiles.Count == 0)
            return; // no markdown mirror -> nothing to check

        var debtFiles = mdFiles.Where(f =>
        {
            var name = Path.GetFileName(f).ToLowerInvariant();
            return name.Contains("debt") || name.Contains("substitution");
        }).ToList();

        if (debtFiles.Count == 0)
            return; // no debt-mirror file present -> canonical ledger is the source of truth

        // If a debt mirror exists, it must NAME the debt.
        var mentionsDebt = debtFiles.Any(f =>
            File.ReadAllText(f).Contains("D-RENDER-SLIDESHOW", StringComparison.Ordinal));

        mentionsDebt.Should().BeTrue(Reason(
            $"silent-debt-mirror|mirror-files={debtFiles.Count}|" +
            "any-debt-mirror-must-name-D-RENDER-SLIDESHOW-verbatim"));
    }

    // ─── helpers ───────────────────────────────────────────────────────

    private static List<string> DiscoverEngineClassNames()
    {
        var asm = typeof(CinematicRenderService.Engines.SlideshowEngine).Assembly;
        return asm.GetTypes()
            .Where(t =>
                t.IsClass
                && !t.IsAbstract
                && t.IsPublic
                && t.Namespace == "CinematicRenderService.Engines"
                && typeof(IRenderEngine).IsAssignableFrom(t))
            .Select(t => t.Name)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();
    }

    private static string ResolveRepoFolder(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
                return Path.Combine(dir.FullName, relative);
            dir = dir.Parent;
        }
        return relative;
    }
}
