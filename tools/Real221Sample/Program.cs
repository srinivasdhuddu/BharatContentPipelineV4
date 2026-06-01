// KAN-353 — Real221Sample
//
// Drives Real221Producer end-to-end through a FileReceiptBus on a
// temp directory: 221 real signed ErseProposalBundle envelopes
// (one per beatIndex 0..220) round-trip through the bus, the
// producer reads them back, and we then build a signed
// FinalAcceptanceBundle (E27) over the 221 REAL receipt hashes.
//
// Writes the per-commit artefact bar to disk:
//
//   tests/fixtures/rcos-221/manifest.json     real 221 receipt hashes
//   samples/kan-353/final-acceptance.json     signed E27 bundle
//   samples/kan-353/final-acceptance-tampered.json (verify=false, gate proven)
//
// Fails the process if any signature does not verify.

using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.FinalAcceptance.V1;
using SharedLibrary.Intelligence.Real221.V1;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Receipts;

const string FixedJobId = "job_kan_353_real_221";
const string OutputRoot = "samples/kan-353";
const string FixtureRoot = "tests/fixtures/rcos-221";
Directory.CreateDirectory(OutputRoot);
Directory.CreateDirectory(FixtureRoot);

// Deterministic seed hash — fixture rule #10.
var seedMaterial = Encoding.UTF8.GetBytes("rcos-l7-real-221-fixture-seed|2026-05-12");
var seedHash = Convert.ToHexString(Blake2bHash.Hash(seedMaterial, 32).Digest);

var enumOpts = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = null,
    DictionaryKeyPolicy = null,
    NumberHandling = JsonNumberHandling.Strict,
    Converters = { new JsonStringEnumConverter() },
};

// 1. Real FileReceiptBus on a temp dir — no in-memory shortcut.
string busDir = Path.Combine(Path.GetTempPath(), "rcos-real221-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(busDir);
IReceiptBus bus = new FileReceiptBus(busDir);

// 2. Produce 221 real signed envelopes; round-trip; collect hashes.
Real221Manifest manifest;
try
{
    manifest = await Real221Producer.ProduceAsync(
        bus, FixedJobId, seedHash,
        ReceiptKeys.D, ReceiptKeys.E, ReceiptKeys.N);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"kan-353|producer-failed|{ex.Message}");
    return 1;
}

if (manifest.ReceiptHashesBlake2b.Length != 221)
{
    Console.Error.WriteLine($"kan-353|manifest-count-wrong|{manifest.ReceiptHashesBlake2b.Length}");
    return 1;
}
if (manifest.ReceiptHashesBlake2b.Distinct().Count() != 221)
{
    Console.Error.WriteLine("kan-353|duplicate-receipt-hashes");
    return 1;
}

File.WriteAllText(
    Path.Combine(FixtureRoot, "manifest.json"),
    JsonSerializer.Serialize(manifest, enumOpts));

// 3. Assemble + sign FinalAcceptanceBundle over the REAL hashes.
string pillarsHash         = TagHash("pillars-attestation", manifest.ReceiptHashesBlake2b);
string replayHash          = TagHash("replay-publication", manifest.ReceiptHashesBlake2b);
string creatorTimelineHash = TagHash("creator-timeline", manifest.ReceiptHashesBlake2b);
string selfJournalHash     = TagHash("self-journal-entry", manifest.ReceiptHashesBlake2b);

var unsigned = FinalAcceptanceBundleSigner.Assemble(
    receiptHashes: manifest.ReceiptHashesBlake2b,
    pillarsAttestationHash: pillarsHash,
    replayPublicationHash: replayHash,
    creatorTimelineHash: creatorTimelineHash,
    selfJournalEntryHash: selfJournalHash,
    acceptedAtMicros: 1_747_051_200_000_000L,
    allGatesGreen: true);
var signed = FinalAcceptanceBundleSigner.Sign(unsigned, ReceiptKeys.D, ReceiptKeys.E, ReceiptKeys.N);
if (!FinalAcceptanceBundleSigner.Verify(signed, ReceiptKeys.E, ReceiptKeys.N))
{
    Console.Error.WriteLine("kan-353|final-acceptance-verify-failed");
    return 1;
}
File.WriteAllText(
    Path.Combine(OutputRoot, "final-acceptance.json"),
    JsonSerializer.Serialize(signed, enumOpts));

// Tampered companion: replace one receipt hash → verify must fail.
var tamperedHashes = signed.ReceiptHashesBlake2b.SetItem(0, "ALIEN-HASH-DOES-NOT-EXIST");
var tampered = signed with { ReceiptHashesBlake2b = tamperedHashes };
bool tamperedVerifies = FinalAcceptanceBundleSigner.Verify(tampered, ReceiptKeys.E, ReceiptKeys.N);
File.WriteAllText(
    Path.Combine(OutputRoot, "final-acceptance-tampered.json"),
    JsonSerializer.Serialize(tampered, enumOpts));
if (tamperedVerifies)
{
    Console.Error.WriteLine("kan-353|tamper-detection-failed");
    return 1;
}

// 4. Clean up the temp bus dir so the fixture is portable.
try { Directory.Delete(busDir, recursive: true); } catch { /* best-effort cleanup */ }

Console.WriteLine("kan-353|ok");
Console.WriteLine($"kan-353|jobId={manifest.JobId}");
Console.WriteLine($"kan-353|seedHash={manifest.SeedHashBlake2b}");
Console.WriteLine($"kan-353|totalReceipts={manifest.TotalReceipts}");
Console.WriteLine($"kan-353|receiptsMerkle={manifest.ReceiptsMerkleHashBlake2b}");
Console.WriteLine($"kan-353|acceptanceHash={signed.AcceptanceHashBlake2b}");
Console.WriteLine($"kan-353|firstReceiptHash={manifest.ReceiptHashesBlake2b[0]}");
Console.WriteLine($"kan-353|lastReceiptHash={manifest.ReceiptHashesBlake2b[^1]}");
return 0;

static string TagHash(string tag, ImmutableArray<string> hashes)
{
    var sb = new StringBuilder();
    sb.Append($"cinema.rcos.real221.{tag}:").Append(hashes.Length);
    foreach (var h in hashes) sb.Append('|').Append(h);
    var d = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);
    return Convert.ToHexString(d.Digest);
}
