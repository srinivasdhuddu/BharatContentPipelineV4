// KAN-365 — MultiverseSample
//
// Drives CinematicMultiverseExplorer end-to-end for three charter
// variant counts (5, 12, 20) at a fixed beat. Writes:
//
//   samples/kan-365/multiverse-selection-5.json   signed 5-variant bundle
//   samples/kan-365/multiverse-selection-12.json  signed 12-variant bundle
//   samples/kan-365/multiverse-selection-20.json  signed 20-variant bundle
//   samples/kan-365/multiverse-selection.json     copy of the 12-variant bundle (default)
//   samples/kan-365/multiverse-selection-tampered.json (verify=false)
//
// Fails the process if any signature does not verify or if the
// tampered companion still verifies.

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Multiverse.V1;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Receipts;

const string FixedJobId = "job_kan_365_multiverse";
const int FixedBeatIndex = 7;
const string OutputRoot = "samples/kan-365";
Directory.CreateDirectory(OutputRoot);

var seedMaterial = Encoding.UTF8.GetBytes("rcos-l7.5-multiverse-fixture-seed|2026-05-12");
var seedHash = Convert.ToHexString(Blake2bHash.Hash(seedMaterial, 32).Digest);

var jsonOpts = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = null,
    DictionaryKeyPolicy = null,
    NumberHandling = JsonNumberHandling.Strict,
    Converters = { new JsonStringEnumConverter() },
};

int[] charterCounts = { 5, 12, 20 };
MultiverseSelectionBundle? defaultBundle = null;

foreach (int count in charterCounts)
{
    var bundle = CinematicMultiverseExplorer.Explore(
        jobId: FixedJobId,
        beatIndex: FixedBeatIndex,
        parentSeedHashBlake2b: seedHash,
        variantCount: count,
        d: ReceiptKeys.D, eExp: ReceiptKeys.E, n: ReceiptKeys.N);

    if (!MultiverseSelectionBundleSigner.Verify(bundle, ReceiptKeys.E, ReceiptKeys.N))
    {
        Console.Error.WriteLine($"kan-365|verify-failed|n={count}");
        return 1;
    }

    File.WriteAllText(
        Path.Combine(OutputRoot, $"multiverse-selection-{count}.json"),
        JsonSerializer.Serialize(bundle, jsonOpts));

    Console.WriteLine($"kan-365|ok|variantCount={count}|selectedIndex={bundle.SelectedVariantIndex}|aggregate={bundle.SelectedAggregateScoreThousandths}|selectionHash={bundle.SelectionHashBlake2b}");

    if (count == 12) defaultBundle = bundle;
}

if (defaultBundle is null)
{
    Console.Error.WriteLine("kan-365|default-bundle-missing");
    return 1;
}

// Default artefact = 12-variant bundle (mid-range, easiest to read).
File.WriteAllText(
    Path.Combine(OutputRoot, "multiverse-selection.json"),
    JsonSerializer.Serialize(defaultBundle, jsonOpts));

// Tampered companion: flip the selected index to a different variant.
int alt = defaultBundle.SelectedVariantIndex == 0 ? 1 : 0;
var tampered = defaultBundle with { SelectedVariantIndex = alt };
bool tamperedVerifies = MultiverseSelectionBundleSigner.Verify(tampered, ReceiptKeys.E, ReceiptKeys.N);
File.WriteAllText(
    Path.Combine(OutputRoot, "multiverse-selection-tampered.json"),
    JsonSerializer.Serialize(tampered, jsonOpts));
if (tamperedVerifies)
{
    Console.Error.WriteLine("kan-365|tamper-detection-failed");
    return 1;
}

Console.WriteLine($"kan-365|jobId={FixedJobId}");
Console.WriteLine($"kan-365|seedHash={seedHash}");
Console.WriteLine($"kan-365|defaultSelectionHash={defaultBundle.SelectionHashBlake2b}");
Console.WriteLine($"kan-365|defaultFrontierMerkle={defaultBundle.FrontierMerkleHashBlake2b}");
Console.WriteLine($"kan-365|defaultSelectedIndex={defaultBundle.SelectedVariantIndex}");
Console.WriteLine($"kan-365|defaultSelectedHash={defaultBundle.SelectedVariantBundleHashBlake2b}");
return 0;
