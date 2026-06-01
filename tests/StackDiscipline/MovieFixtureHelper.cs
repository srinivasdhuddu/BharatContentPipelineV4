// Shared fixture builder for MovieCompositionV2 — used by movie lock gates.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.CharacterKit.V1;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Cmr.V1;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Dca.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.EmergentScore.V1;
using SharedLibrary.Intelligence.EnvironmentScene.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Erm.V1;
using SharedLibrary.Intelligence.Ets.V1;
using SharedLibrary.Intelligence.GenrePolicy.V1;
using SharedLibrary.Intelligence.Lipsync.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V2;
using SharedLibrary.Intelligence.Nes.V1;
using SharedLibrary.Intelligence.Performance.V1;
using SharedLibrary.Intelligence.PillarBoundary.V1;
using SharedLibrary.Intelligence.Sml.V1;
using SharedLibrary.Intelligence.Sml.V2;
using SharedLibrary.Intelligence.SymbolicVfx.V1;
using SharedLibrary.Intelligence.Taxonomy.V1;

namespace StackDiscipline;

public static class MovieFixtureHelper
{
    public static string Hex64(string s) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    public static Dictionary<EmotionFieldId, double> Rasa() => new()
    {
        [EmotionFieldId.Bhaya]     = 0.05,
        [EmotionFieldId.Karuna]    = 0.10,
        [EmotionFieldId.Shanta]    = 0.10,
        [EmotionFieldId.Rudra]     = 0.05,
        [EmotionFieldId.Vira]      = 0.10,
        [EmotionFieldId.Hasya]     = 0.05,
        [EmotionFieldId.Adbhuta]   = 0.10,
        [EmotionFieldId.Bibhatsa]  = 0.05,
        [EmotionFieldId.Shringara] = 0.40,
    };

    public static LokaAnchor MakeAnchor(BigInteger d, BigInteger e, BigInteger n) =>
        LokaAnchorSigner.Mint(LokaAnchorId.Vrindavan, Rasa(), 0.1, 0.2, "grove",
            LanguageNativityLane.Lane01, d, e, n);

    public static LiminalThresholdTable Thresholds(BigInteger d, BigInteger e, BigInteger n)
    {
        var rows = LiminalThresholdCanon.CanonRows();
        var entries = rows.Select(r => new LiminalThresholdEntry(
            r.genre, (int)r.genre, r.enterLiminal, r.enterArchetypal)).ToList();
        return LiminalThresholdTableSigner.Mint(entries, d, e, n);
    }

    public static BrfActivation MakeAct(GenreId g, double i, BigInteger d, BigInteger e, BigInteger n) =>
        BrfActivationKernel.Step(LokaAnchorId.Vrindavan, g, i, Thresholds(d, e, n),
            Hex64("og"), Hex64("ag"), d, e, n);

    public static (List<MovieFrame>, List<BrfResonanceLink>) BuildPassingMovie(BigInteger d, BigInteger e, BigInteger n)
    {
        var lokas      = new[] { LokaAnchorId.Vrindavan, LokaAnchorId.Mathura, LokaAnchorId.Kurukshetra, LokaAnchorId.Lanka };
        var genres     = new[] { GenreId.Devotional, GenreId.Action };
        var archetypes = new[] { TerrainArchetypeId.Grove, TerrainArchetypeId.Battlefield, TerrainArchetypeId.Forest, TerrainArchetypeId.Riverbank };
        var frames = new List<MovieFrame>();
        int idx = 0;
        for (int i = 0; i < lokas.Length; i++)
        for (int j = 0; j < genres.Length; j++)
        {
            var (lim, arch) = genres[j] == GenreId.Devotional ? (0.40, 0.60) : (0.65, 0.85);
            var beauty = BeautyFrameSigner.Mint($"f-{idx}", lokas[i], genres[j],
                new BeautyHarmonics(0.80, 0.80, 0.80, 0.80), d, e, n);
            var actL = BrfActivationKernel.Step(lokas[i], genres[j], lim, Thresholds(d, e, n), Hex64("og"), Hex64("ag"), d, e, n);
            frames.Add(new MovieFrame($"f-{idx++}", lokas[i], genres[j], archetypes[i], beauty, actL));
            beauty = BeautyFrameSigner.Mint($"f-{idx}", lokas[i], genres[j],
                new BeautyHarmonics(0.80, 0.80, 0.80, 0.80), d, e, n);
            var actA = BrfActivationKernel.Step(lokas[i], genres[j], arch, Thresholds(d, e, n), Hex64("og"), Hex64("ag"), d, e, n);
            frames.Add(new MovieFrame($"f-{idx++}", lokas[i], genres[j], archetypes[i], beauty, actA));
        }
        var links = new List<BrfResonanceLink>
        {
            BrfResonanceLinkSigner.Mint(LokaAnchorId.Vrindavan,  LokaAnchorId.Mathura,     new(0.8, 0.7, 0.6, 0.9), d, e, n),
            BrfResonanceLinkSigner.Mint(LokaAnchorId.Mathura,    LokaAnchorId.Kurukshetra, new(0.7, 0.7, 0.7, 0.7), d, e, n),
            BrfResonanceLinkSigner.Mint(LokaAnchorId.Kurukshetra,LokaAnchorId.Lanka,       new(0.6, 0.8, 0.5, 0.9), d, e, n),
            BrfResonanceLinkSigner.Mint(LokaAnchorId.Lanka,      LokaAnchorId.Vrindavan,   new(0.9, 0.6, 0.7, 0.8), d, e, n),
        };
        return (frames, links);
    }

    public static SharedLibrary.Intelligence.CharacterKit.V1.CharacterKit MakeKit(string id, BigInteger d, BigInteger e, BigInteger n) =>
        CharacterKitSigner.Mint(id, Hex64("rig:" + id), Hex64("mesh:" + id),
            Hex64("blend:" + id), Hex64("voice:" + id),
            new[] { "speak", "smile" },
            new Dictionary<LanguageNativityLane, string> { [LanguageNativityLane.Lane01] = Hex64("ovl:" + id) },
            d, e, n);

    public static PerformanceBundle MakeBundle(string beatId, BigInteger d, BigInteger e, BigInteger n)
    {
        var kit = MakeKit("krishna", d, e, n);
        var ls = MultilingualLipsyncScheduleSigner.Mint(0, Hex64("text:" + beatId), new[]
        {
            new LipsyncEvent(0, 500, VisemeId.V01, (int)VisemeId.V01),
            new LipsyncEvent(500, 500, VisemeId.V02, (int)VisemeId.V02),
        }, d, e, n);
        var pose = BodyPoseTrackSigner.Mint(kit.IdentityHashBlake2bHex, 0, new[]
        {
            new BodyPoseKeyframe(0,    BodyPoseChannel.SpineTilt, (int)BodyPoseChannel.SpineTilt, 0.10),
            new BodyPoseKeyframe(1000, BodyPoseChannel.SpineTilt, (int)BodyPoseChannel.SpineTilt, 0.05),
        }, d, e, n);
        return PerformanceBundleSigner.Assemble(beatId, kit, ls, pose, d, e, n);
    }

    public static EnvironmentNarrativeSnapshot MakeEns(string beatId, int seed, BigInteger d, BigInteger e, BigInteger n)
    {
        var scene = GeometryNodesSceneSigner.Mint(TerrainArchetypeId.Grove, seed, new[]
        {
            new GnPropPlacement(PropClass.Tree, (int)PropClass.Tree, 0, 5, 0, 0, 0, 1.0),
        }, d, e, n);
        return EnvironmentNarrativeSnapshotSigner.Bind(beatId, MakeAnchor(d, e, n),
            MakeAct(GenreId.Devotional, 0.5, d, e, n),
            scene, new[] { BodyPoseChannel.SpineTilt }, d, e, n);
    }

    public static RviEmission MakeRvi(string beatId, BigInteger d, BigInteger e, BigInteger n) =>
        RviEmissionSigner.Emit(beatId, MakeAnchor(d, e, n), "grove", new[]
        {
            new RviImpulse(ReactionHandleSlot.LightTemperature, (int)ReactionHandleSlot.LightTemperature, 0, 0.7, 500),
        }, d, e, n);

    public static CrossPillarBoundaryReceipt MakeReceipt(long seq, string beat, PillarId src, PillarId dst, string lbl,
                                                          BigInteger d, BigInteger e, BigInteger n)
    {
        var inv = new[]
        {
            new BoundaryInvariantCheck("identity-hash-bound", true),
            new BoundaryInvariantCheck("beat-index-matches",  true),
            new BoundaryInvariantCheck("rsa-signature-verifies", true),
        };
        return CrossPillarBoundaryReceiptSigner.Mint(seq, beat, src, dst,
            Hex64($"src-{seq}-{lbl}"), Hex64($"dst-{seq}-{lbl}"), inv, d, e, n);
    }

    public static IReadOnlyList<PressureSample> ClassicArc(int frames = 120)
    {
        var list = new List<PressureSample>(frames);
        var peak = frames / 2;
        for (int i = 0; i < frames; i++)
        {
            double p = i <= peak ? (0.9 * i / peak) : (0.9 * (frames - 1 - i) / (frames - 1 - peak));
            list.Add(new PressureSample(i * 30, p));
        }
        return list;
    }

    public static MovieComposition BuildV1(string movieId, BigInteger d, BigInteger e, BigInteger n)
    {
        var (frames, links) = BuildPassingMovie(d, e, n);
        var verdict = CrossGenreEngine.Evaluate(movieId, frames, links, d, e, n);
        var arc     = NesEmergenceEngine.Emerge(movieId, ClassicArc(), d, e, n);

        var dcaBeats = new List<AttentionBeat>();
        for (int i = 0; i < arc.Beats.Count; i++)
            dcaBeats.Add(new AttentionBeat(i, LokaAnchorId.Vrindavan, (int)LokaAnchorId.Vrindavan, 0.4, 0.05));
        var dca = DcaAttentionScheduler.Schedule(movieId, dcaBeats, d, e, n);
        var ets = EtsScalingEngine.Compose(movieId, dcaBeats.Select(b => (b.BeatId, b.EmotionalIntensity, 1000.0)).ToArray(), d, e, n);

        var beatIds = new[] { "beat-0", "beat-1", "beat-2", "beat-3" };
        var perfs   = beatIds.Select(b => MakeBundle(b, d, e, n)).ToList();
        var enss    = beatIds.Select((b, i) => MakeEns(b, i + 1, d, e, n)).ToList();
        var rvis    = beatIds.Select(b => MakeRvi(b, d, e, n)).ToList();
        var scores  = beatIds.Select(b => EmergentScoreEngine.Derive(b, MakeAnchor(d, e, n), GenreId.Devotional, Rasa(), 0.6, d, e, n)).ToList();

        var receipts = new[]
        {
            MakeReceipt(0, "beat-0", PillarId.Brf,           PillarId.Performance, "k0", d, e, n),
            MakeReceipt(1, "beat-1", PillarId.Performance,   PillarId.Environment, "k1", d, e, n),
            MakeReceipt(2, "beat-2", PillarId.Environment,   PillarId.SymbolicVfx, "k2", d, e, n),
            MakeReceipt(3, "beat-3", PillarId.EmergentScore, PillarId.Lipsync,     "k3", d, e, n),
        };
        var erse = EpisodicReceiptSyncSigner.Synchronize("episode-" + movieId, receipts, d, e, n);

        return MovieComposer.Compose(movieId, arc, dca, ets, perfs, enss, rvis, scores, verdict, erse, d, e, n);
    }

    public static EnsEmotionalTensor SignedTensor(string beat, int seed, BigInteger d, BigInteger e, BigInteger n) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Sample(beat, seed), d, e, n);

    public static CmsRigCurveReceipt MakeCms(string beat, int seed, BigInteger d, BigInteger e, BigInteger n) =>
        CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(SignedTensor(beat, seed, d, e, n), "krishna"), d, e, n);

    public static MeiEnvironmentReceipt MakeMei(string beat, int seed, BigInteger d, BigInteger e, BigInteger n) =>
        MeiEnvironmentSigner.Sign(MeiEnvironmentSigner.Assemble(SignedTensor(beat, seed, d, e, n),
            "story", "nativity"), d, e, n);

    public static ErmRenderReceipt MakeErm(string beat, int seed, BigInteger d, BigInteger e, BigInteger n) =>
        ErmRenderSigner.Sign(ErmRenderSigner.Assemble(SignedTensor(beat, seed, d, e, n),
            "story", "nativity"), d, e, n);

    public static WorldMemoryLedgerReceipt MakeCmrEmptyLedger(BigInteger d, BigInteger e, BigInteger n)
    {
        var req = CinemaOsRequestSigner.Sign(
            CinemaOsRequestSigner.Assemble(
                jobId: "job-1",
                story:  StoryCategory.T7KrishnaArjunaMythology,
                lane:   NativityLane.N01Telugu,
                format: OutputFormat.F6MythologicalRuntime,
                dim:    DimensionalStyle.Dim3DFull,
                seed:   42,
                utcIso: "2026-05-04T12:00:00Z"),
            d, e, n);
        return WorldMemoryLedgerSigner.Sign(WorldMemoryLedgerSigner.Empty(req), d, e, n);
    }

    public static SmlPoseProjection MakeSml(ArchetypeKind a, BigInteger d, BigInteger e, BigInteger n)
    {
        var motion = SmlMotionSigner.Sign(SmlMotionSigner.Assemble("shot-" + a, "krishna", a), d, e, n);
        return SmlPoseProjector.Project(motion, 0.8, d, e, n);
    }

    public static MovieCompositionV2 BuildV2(string movieId, BigInteger d, BigInteger e, BigInteger n)
    {
        var v1 = BuildV1(movieId, d, e, n);
        var cms = new[] { MakeCms("beat-0", 1, d, e, n), MakeCms("beat-1", 2, d, e, n), MakeCms("beat-2", 3, d, e, n), MakeCms("beat-3", 4, d, e, n) };
        var mei = new[] { MakeMei("beat-0", 1, d, e, n), MakeMei("beat-1", 2, d, e, n), MakeMei("beat-2", 3, d, e, n), MakeMei("beat-3", 4, d, e, n) };
        var erm = new[] { MakeErm("beat-0", 1, d, e, n), MakeErm("beat-1", 2, d, e, n), MakeErm("beat-2", 3, d, e, n), MakeErm("beat-3", 4, d, e, n) };
        var sml = new[] { MakeSml(ArchetypeKind.Hero, d, e, n), MakeSml(ArchetypeKind.Villain, d, e, n), MakeSml(ArchetypeKind.Neutral, d, e, n) };
        var cmr = MakeCmrEmptyLedger(d, e, n);
        return MovieComposerV2.Compose(v1, cms, mei, cmr, erm, sml, d, e, n);
    }
}
