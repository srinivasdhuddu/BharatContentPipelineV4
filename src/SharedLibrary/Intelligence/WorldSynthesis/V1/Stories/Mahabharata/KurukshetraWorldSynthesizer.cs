// RCOS-L8 (KAN-351) — Kurukshetra battlefield world synthesiser.           // FORBIDDEN-LITERAL-ALLOWED: file-header naming the KAN-351 world-synthesiser surface.
//
// Pure stateless static. Given (jobId, seedHash, scaleTier), produces
// a deterministic WorldSynthesisBundle for the Kurukshetra battlefield:    // FORBIDDEN-LITERAL-ALLOWED: file-header (continued) describing the produced bundle target.
//
//   1. Heightmap: Voronoi-perturbed value noise (Blake2b-seeded).
//   2. Terrain stats: min/max/mean elevation, roughness — derived
//      from the heightmap, not from the seed directly.
//   3. Scatter rules: dust, scrub, boulders — densities mapped to
//      scale tier (Intimate/Epic/Cosmic).
//   4. Node graph: typed Geometry Nodes ops (Mesh Grid -> Set Position
//      from heightmap -> Distribute Points on Faces -> For Each Element
//      scatter zone -> Volume fog -> Output) — Blender 4.x compatible.
//   5. Look-dev scoring: contrast (heightmap dynamic range), composition
//      (roughness vs scale-tier sweet-spot), atmospheric (fog/scatter
//      density). Aggregate must clear AcceptanceFloorThousandths.
//
// Reason-trace: cinema.rcos.world

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.WorldSynthesis.V1;

public static class KurukshetraWorldSynthesizer
{
    public const string Ns = "cinema.rcos.world";

    /// <summary>Fixed UTC stamp so re-runs are byte-equal.</summary>
    public const string FixedUtcIso = "2026-05-12T12:00:00Z";

    /// <summary>Source heightmap resolution (square). Look-dev preview is downsampled.</summary>
    public const int HeightmapResolution = 128;

    public static WorldSynthesisBundle Synthesise(
        string jobId,
        string seedHashBlake2b,
        WorldScaleTier scaleTier,
        BigInteger d, BigInteger eExp, BigInteger n,
        string? synthesisedAtUtcIso = null)
    {
        if (string.IsNullOrWhiteSpace(jobId)) throw new ArgumentException($"{Ns}|jobId-empty", nameof(jobId));
        if (string.IsNullOrWhiteSpace(seedHashBlake2b))
            throw new ArgumentException($"{Ns}|seedHash-empty", nameof(seedHashBlake2b));
        if (!Enum.IsDefined(typeof(WorldScaleTier), scaleTier))
            throw new ArgumentOutOfRangeException(nameof(scaleTier));

        // 1. Heightmap.
        string seedMaterial = string.Format(
            CultureInfo.InvariantCulture,
            "{0}.kurukshetra:{1}|{2}|{3}",
            Ns, jobId, seedHashBlake2b, scaleTier);

        var heightmap = DeterministicHeightmap.Generate(seedMaterial, HeightmapResolution, HeightmapResolution);
        string heightmapHash = DeterministicHeightmap.Hash(heightmap);

        // 2. Terrain stats.
        (int widthM, int depthM, int minElM, int maxElM) = TerrainGeometryForTier(scaleTier);
        var (minMm, maxMm, meanMm, rough) = DeterministicHeightmap.ComputeStats(heightmap, minElM, maxElM);
        var terrain = new TerrainStats(
            WidthMetres: widthM,
            DepthMetres: depthM,
            HeightmapTileMetres: widthM / 16,
            MinElevationMillis: minMm,
            MaxElevationMillis: maxMm,
            MeanElevationMillis: meanMm,
            RoughnessThousandths: rough,
            HeightmapSeedHashBlake2b: heightmapHash);

        // 3. Scatter rules — densities scale-tier dependent.
        var scatter = BuildScatterRules(scaleTier);

        // 4. Geometry Nodes graph — typed ops, canonical order.
        var nodeGraph = BuildNodeGraph();

        // 5. Look-dev preview score.
        var lookDev = ScoreLookDev(heightmap, terrain, scaleTier, scatter);
        bool accepted = lookDev.LookDevAggregateThousandths >= LookDevPreview.AcceptanceFloorThousandths;

        // Emit the Blender 4.x Python script and hash it.
        var draft = new WorldSynthesisBundle(
            Schema: WorldSynthesisBundle.SchemaTag,
            JobId: jobId,
            WorldId: WorldSynthesisBundle.KurukshetraWorldId,
            ScaleTier: scaleTier,
            SeedHashBlake2b: seedHashBlake2b,
            Terrain: terrain,
            ScatterRules: scatter,
            NodeGraph: nodeGraph,
            GeometryNodesScriptHashBlake2b: "",
            LookDev: lookDev,
            LookDevAccepted: accepted,
            SynthesisedAtUtcIso: synthesisedAtUtcIso ?? FixedUtcIso,
            WorldHashBlake2b: "",
            SignatureHex: "");

        byte[] script = GeometryNodesScriptEmitter.Emit(draft);
        string scriptHash = GeometryNodesScriptEmitter.Hash(script);
        var withScript = draft with { GeometryNodesScriptHashBlake2b = scriptHash };

        if (!accepted)
        {
            // Honest scope: do not sign rejected look-dev. Caller is responsible for
            // raising scale tier or reseeding.
            throw new InvalidOperationException($"{Ns}|lookdev-rejected|aggregate={lookDev.LookDevAggregateThousandths}|floor={LookDevPreview.AcceptanceFloorThousandths}");
        }

        return WorldSynthesisBundleSigner.Sign(withScript, d, eExp, n);
    }

    private static (int widthM, int depthM, int minMm, int maxMm) TerrainGeometryForTier(WorldScaleTier tier) => tier switch
    {
        WorldScaleTier.Intimate => (256, 256, -2000, 4000),
        WorldScaleTier.Epic     => (1024, 1024, -3000, 12000),
        WorldScaleTier.Cosmic   => (4096, 4096, -8000, 40000),
        _ => throw new InvalidOperationException($"{Ns}|unknown-tier:{tier}"),
    };

    private static ImmutableArray<ScatterRule> BuildScatterRules(WorldScaleTier tier)
    {
        // Densities expressed in items per m² × 1000 — keep integer-only.
        int dust = tier switch { WorldScaleTier.Intimate => 250, WorldScaleTier.Epic => 800, WorldScaleTier.Cosmic => 1600, _ => 0 };
        int scrub = tier switch { WorldScaleTier.Intimate => 40, WorldScaleTier.Epic => 90, WorldScaleTier.Cosmic => 110, _ => 0 };
        int boulder = tier switch { WorldScaleTier.Intimate => 4, WorldScaleTier.Epic => 12, WorldScaleTier.Cosmic => 22, _ => 0 };

        var b = ImmutableArray.CreateBuilder<ScatterRule>(3);
        b.Add(new ScatterRule("dust",    dust,    900, "assets/kurukshetra/dust.gltf",    8));
        b.Add(new ScatterRule("scrub",   scrub,   650, "assets/kurukshetra/scrub.gltf",  20));
        b.Add(new ScatterRule("boulder", boulder, 450, "assets/kurukshetra/boulder.gltf", 45));
        return b.MoveToImmutable();
    }

    private static ImmutableArray<GeometryNodeOp> BuildNodeGraph()
    {
        // Canonical typed Geometry Nodes graph — Blender 4.x compatible nodes.
        var b = ImmutableArray.CreateBuilder<GeometryNodeOp>(8);
        b.Add(NewOp(0, "GeometryNodeMeshGrid",                  new[] { "vertices_x", "vertices_y" }, new[] { "mesh" }));
        b.Add(NewOp(1, "GeometryNodeImageTexture",              new[] { "image:heightmap" },            new[] { "color", "alpha" }));
        b.Add(NewOp(2, "GeometryNodeSetPosition",               new[] { "geometry:0", "offset:1.r" },   new[] { "geometry" }));
        b.Add(NewOp(3, "GeometryNodeDistributePointsOnFaces",   new[] { "mesh:2", "density:scatter.dust" }, new[] { "points" }));
        b.Add(NewOp(4, "GeometryNodeForeachGeometryElementInput", new[] { "geometry:3" },               new[] { "element" }));
        b.Add(NewOp(5, "GeometryNodeInstanceOnPoints",          new[] { "points:4", "instance:scrub" }, new[] { "instances" }));
        b.Add(NewOp(6, "GeometryNodeMeshToVolume",              new[] { "mesh:2", "density:fog" },      new[] { "volume" }));
        b.Add(NewOp(7, "NodeGroupOutput",                       new[] { "geometry:5", "volume:6" },     Array.Empty<string>()));
        return b.MoveToImmutable();
    }

    private static GeometryNodeOp NewOp(int idx, string nodeType, string[] inputs, string[] outputs)
        => new(idx, nodeType, inputs.ToImmutableArray(), outputs.ToImmutableArray());

    private static LookDevPreview ScoreLookDev(
        ushort[,] heightmap, TerrainStats terrain, WorldScaleTier tier, ImmutableArray<ScatterRule> scatter)
    {
        // Contrast = (max - min) over the heightmap, normalised against the tier range.
        int hRangeMm = terrain.MaxElevationMillis - terrain.MinElevationMillis;
        int tierMaxRangeMm = tier switch
        {
            WorldScaleTier.Intimate => 6000,
            WorldScaleTier.Epic     => 15000,
            WorldScaleTier.Cosmic   => 48000,
            _ => 1,
        };
        int contrast = (int)Math.Min(1000L, (long)hRangeMm * 1000 / tierMaxRangeMm);
        if (contrast < 0) contrast = 0;

        // Composition = roughness sweet-spot. Each tier has a preferred
        // roughness band; distance to band centre scores down from 1000.
        (int lo, int hi) = tier switch
        {
            WorldScaleTier.Intimate => (60, 220),
            WorldScaleTier.Epic     => (140, 340),
            WorldScaleTier.Cosmic   => (220, 480),
            _ => (0, 1000),
        };
        int rough = terrain.RoughnessThousandths;
        int composition;
        if (rough >= lo && rough <= hi)
        {
            composition = 1000;
        }
        else
        {
            int delta = rough < lo ? (lo - rough) : (rough - hi);
            composition = 1000 - Math.Min(1000, delta * 4);
            if (composition < 0) composition = 0;
        }

        // Atmospheric = total scatter density (dust + scrub + boulder) mapped
        // to a tier-specific reference. The original Blender audit calls out
        // "dust density driven by season"; we honour that with deterministic
        // density caps per tier.
        int total = 0;
        foreach (var s in scatter) total += s.DensityPerSquareMetreThousandths;
        int reference = tier switch
        {
            WorldScaleTier.Intimate => 300,
            WorldScaleTier.Epic     => 900,
            WorldScaleTier.Cosmic   => 1800,
            _ => 1000,
        };
        int atmospheric = (int)Math.Min(1000L, (long)total * 1000 / reference);

        int aggregate = (contrast + composition + atmospheric) / 3;

        // Preview = 64x64 downsample hash.
        var preview = DeterministicHeightmap.EncodePgm8(heightmap, 64, 64);
        string previewHash = Convert.ToHexString(Blake2bHash.Hash(preview, 32).Digest);

        return new LookDevPreview(
            PreviewWidth: 64,
            PreviewHeight: 64,
            PreviewHeightmapHashBlake2b: previewHash,
            ContrastScoreThousandths: contrast,
            CompositionScoreThousandths: composition,
            AtmosphericScoreThousandths: atmospheric,
            LookDevAggregateThousandths: aggregate);
    }
}
