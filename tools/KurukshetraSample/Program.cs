// KAN-351 — KurukshetraSample
//
// Drives KurukshetraWorldSynthesizer end-to-end for the Epic scale
// tier (the canonical Kurukshetra fixture), then writes:
//
//   samples/kan-351/kurukshetra-world.json          signed bundle
//   samples/kan-351/kurukshetra-world-tampered.json (verify=false)
//   samples/kan-351/kurukshetra-geometry-nodes.py   emitted Blender 4.x script
//   samples/kan-351/kurukshetra-heightmap.pgm       view-source heightmap preview
//
// Fails the process if any signature does not verify or the tampered
// companion still verifies.

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Intelligence.WorldSynthesis.V1;
using SharedLibrary.Receipts;

const string FixedJobId = "job_kan_351_kurukshetra";
const string OutputRoot = "samples/kan-351";
Directory.CreateDirectory(OutputRoot);

var seedMaterial = Encoding.UTF8.GetBytes("rcos-l8-kurukshetra-fixture-seed|2026-05-12");
var seedHash = Convert.ToHexString(Blake2bHash.Hash(seedMaterial, 32).Digest);

var jsonOpts = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = null,
    DictionaryKeyPolicy = null,
    NumberHandling = JsonNumberHandling.Strict,
    Converters = { new JsonStringEnumConverter() },
};

WorldSynthesisBundle bundle;
try
{
    bundle = KurukshetraWorldSynthesizer.Synthesise(
        jobId: FixedJobId,
        seedHashBlake2b: seedHash,
        scaleTier: WorldScaleTier.Epic,
        d: ReceiptKeys.D, eExp: ReceiptKeys.E, n: ReceiptKeys.N);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"kan-351|synth-failed|{ex.Message}");
    return 1;
}

if (!WorldSynthesisBundleSigner.Verify(bundle, ReceiptKeys.E, ReceiptKeys.N))
{
    Console.Error.WriteLine("kan-351|verify-failed");
    return 1;
}

File.WriteAllText(
    Path.Combine(OutputRoot, "kurukshetra-world.json"),
    JsonSerializer.Serialize(bundle, jsonOpts));

// Emit the Blender 4.x Python script. Re-derive via the emitter so the
// .py artefact is independently regeneratable from the bundle.
var draft = bundle with { GeometryNodesScriptHashBlake2b = "", WorldHashBlake2b = "", SignatureHex = "" };
byte[] script = GeometryNodesScriptEmitter.Emit(draft);
string emittedHash = GeometryNodesScriptEmitter.Hash(script);
if (emittedHash != bundle.GeometryNodesScriptHashBlake2b)
{
    Console.Error.WriteLine("kan-351|script-hash-mismatch");
    return 1;
}
File.WriteAllBytes(Path.Combine(OutputRoot, "kurukshetra-geometry-nodes.py"), script);

// View-source heightmap preview (binary PGM P5, 64x64).
const int Res = KurukshetraWorldSynthesizer.HeightmapResolution;
var heightmap = DeterministicHeightmap.Generate(
    string.Format(System.Globalization.CultureInfo.InvariantCulture,
        "cinema.rcos.world.kurukshetra:{0}|{1}|{2}", FixedJobId, seedHash, WorldScaleTier.Epic),
    Res, Res);
byte[] pgm = DeterministicHeightmap.EncodePgm8(heightmap, 64, 64);
File.WriteAllBytes(Path.Combine(OutputRoot, "kurukshetra-heightmap.pgm"), pgm);

// Tampered companion: flip the look-dev accepted flag → verify must fail.
var tampered = bundle with { LookDevAccepted = false };
bool tamperedVerifies = WorldSynthesisBundleSigner.Verify(tampered, ReceiptKeys.E, ReceiptKeys.N);
File.WriteAllText(
    Path.Combine(OutputRoot, "kurukshetra-world-tampered.json"),
    JsonSerializer.Serialize(tampered, jsonOpts));
if (tamperedVerifies)
{
    Console.Error.WriteLine("kan-351|tamper-detection-failed");
    return 1;
}

Console.WriteLine("kan-351|ok");
Console.WriteLine($"kan-351|jobId={bundle.JobId}");
Console.WriteLine($"kan-351|seedHash={seedHash}");
Console.WriteLine($"kan-351|worldHash={bundle.WorldHashBlake2b}");
Console.WriteLine($"kan-351|scriptHash={bundle.GeometryNodesScriptHashBlake2b}");
Console.WriteLine($"kan-351|heightmapHash={bundle.Terrain.HeightmapSeedHashBlake2b}");
Console.WriteLine($"kan-351|previewHash={bundle.LookDev.PreviewHeightmapHashBlake2b}");
Console.WriteLine($"kan-351|lookDev=contrast={bundle.LookDev.ContrastScoreThousandths}|composition={bundle.LookDev.CompositionScoreThousandths}|atmospheric={bundle.LookDev.AtmosphericScoreThousandths}|aggregate={bundle.LookDev.LookDevAggregateThousandths}");
Console.WriteLine($"kan-351|terrain=min={bundle.Terrain.MinElevationMillis}|max={bundle.Terrain.MaxElevationMillis}|roughness={bundle.Terrain.RoughnessThousandths}");
return 0;
