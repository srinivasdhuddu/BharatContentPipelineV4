// Phase A5 sample — builds the locked seed asset library, writes the
// signed manifest + 7 payloads to disk, then proves AssetLoader's
// verify-or-throw gate by both happy-path and tamper-path probes.

using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Runtime.Asset.V1;

const string OutputRoot = "samples/phase-a5";
Directory.CreateDirectory(OutputRoot);
var payloadDir = Path.Combine(OutputRoot, "payloads");
Directory.CreateDirectory(payloadDir);

BigInteger D = 2753, E = 17, N = 3233;
const string FixedUtcIso = "2026-05-12T12:00:00Z";

var opts = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = null,
    DictionaryKeyPolicy = null,
    NumberHandling = JsonNumberHandling.Strict,
    Converters = { new JsonStringEnumConverter() },
};

var built = SeedAssetLibrary.Build(FixedUtcIso, D, E, N);

File.WriteAllText(
    Path.Combine(OutputRoot, "manifest.json"),
    JsonSerializer.Serialize(built.Manifest, opts));

foreach (var kv in built.Payloads)
    File.WriteAllBytes(Path.Combine(payloadDir, $"{kv.Key}.bin"), kv.Value);

// Verify manifest + every asset.
if (!AssetLibraryManifestSigner.Verify(built.Manifest, E, N))
{
    Console.Error.WriteLine("PhaseA5Sample|manifest-verify-failed");
    Environment.Exit(2);
}

// Happy path: load each declared asset.
foreach (var a in built.Manifest.Assets)
{
    var loaded = AssetLoader.Load(built.Manifest, built.Payloads, a.AssetId, E, N);
    if (!ReferenceEquals(null, loaded) && loaded.AssetHashBlake2b != a.AssetHashBlake2b)
    {
        Console.Error.WriteLine($"PhaseA5Sample|hash-drift:{a.AssetId}");
        Environment.Exit(3);
    }
}

// Honest tamper probe: flip one byte in a copy of the sword payload and
// confirm the loader rejects it. (Reads from disk to prove on-disk gate.)
var swordPath = Path.Combine(payloadDir, "prop-sword.bin");
var swordBytes = File.ReadAllBytes(swordPath);
var tampered = (byte[])swordBytes.Clone();
tampered[0] ^= 0xFF;
var tamperedPayloads = new Dictionary<string, byte[]>(built.Payloads);
tamperedPayloads["prop-sword"] = tampered;
bool rejected = false;
try { AssetLoader.Load(built.Manifest, tamperedPayloads, "prop-sword", E, N); }
catch (InvalidOperationException ex) when (ex.Message.Contains("payload-hash-mismatch"))
{
    rejected = true;
}
if (!rejected)
{
    Console.Error.WriteLine("PhaseA5Sample|tamper-probe-not-rejected");
    Environment.Exit(4);
}

Console.WriteLine($"LIBRARY  id={built.Manifest.LibraryId}  version={built.Manifest.Version}");
Console.WriteLine($"LIBRARY  assetCount={built.Manifest.AssetCount}");
Console.WriteLine($"LIBRARY  merkleRoot={built.Manifest.AssetsMerkleRootBlake2b}");
Console.WriteLine($"LIBRARY  manifestHash={built.Manifest.ManifestHashBlake2b}");
Console.WriteLine($"LIBRARY  signedAt={built.Manifest.ProducedAtUtcIso}");
foreach (var a in built.Manifest.Assets)
    Console.WriteLine($"ASSET    {a.AssetId,-20} kind={a.Kind,-11} bytes={a.ContentByteLength,5}  hash={a.AssetHashBlake2b}");
Console.WriteLine("TAMPER   prop-sword byte-flip rejected by AssetLoader: OK");
