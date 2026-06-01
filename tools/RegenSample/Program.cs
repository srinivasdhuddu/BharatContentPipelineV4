// KAN-352 — RegenSample
//
// Drives the real DeterministicErseProposer + CreatorTimelineMomentSigner +
// CreatorSurfaceTimelineSigner end-to-end with the charter RSA triple
// (D=2753, E=17, N=3233), then writes four real artefacts to disk:
//
//   samples/kan-352/erse-bundle.json          — signed E49 bundle, 4 axes
//   samples/kan-352/creator-moment.json       — signed E29 moment (selected)
//   samples/kan-352/creator-timeline.json     — signed E29 timeline (1 moment)
//   samples/kan-352/regenerate-snapshot.html  — offline view-source artefact
//                                               (already shipped as static)
//
// Tampered companion to prove the gate works:
//
//   samples/kan-352/erse-bundle-tampered.json  (one byte flipped → verify=false)
//
// Pattern mirrors KAN-366's ReflectionSample to keep the artefact bar uniform.

using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Erse.V1;
using SharedLibrary.Intelligence.UxCreator.V1;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Receipts;

const string OutputRoot = "samples/kan-352";
Directory.CreateDirectory(OutputRoot);

// Fixed UTC stamp + jobId (charter rule #10 — byte-deterministic fixtures).
const string FixedJobId = "job_kan_352_scene_001";
const int FixedBeatIndex = 3;
const long FixedMomentAtMicros = 1_500_000L; // 1.5 s into the beat.

// Deterministic seed material → seed hash. NEVER a clock or RNG.
var seedMaterial = Encoding.UTF8.GetBytes("rcos-l6-fixture-seed|2026-05-12");
var seedHash = Convert.ToHexString(Blake2bHash.Hash(seedMaterial, 32).Digest);

var enumOpts = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = null, // keep PascalCase to match E49/E29 canonical bytes.
    DictionaryKeyPolicy = null,
    NumberHandling = JsonNumberHandling.Strict,
    Converters = { new JsonStringEnumConverter() },
};

// ---------------- 1. Build + sign ErseProposalBundle (E49). -----------------

var bundle = DeterministicErseProposer.BuildAndSign(
    jobId: FixedJobId,
    beatIndex: FixedBeatIndex,
    seedHashBlake2b: seedHash,
    d: ReceiptKeys.D,
    eExp: ReceiptKeys.E,
    n: ReceiptKeys.N);

if (!ErseProposalBundleSigner.Verify(bundle, ReceiptKeys.E, ReceiptKeys.N))
{
    Console.Error.WriteLine("kan-352|erse-bundle-verify-failed");
    return 1;
}
foreach (var p in bundle.Proposals)
{
    if (!ErseProposalSigner.Verify(p, ReceiptKeys.E, ReceiptKeys.N))
    {
        Console.Error.WriteLine($"kan-352|proposal-verify-failed|{p.Axis}");
        return 1;
    }
    if (!p.NeverGatesDeterminism)
    {
        Console.Error.WriteLine($"kan-352|proposal-gates-determinism|{p.Axis}");
        return 1;
    }
}
if (bundle.Proposals.Length != 4)
{
    Console.Error.WriteLine($"kan-352|axis-count-wrong|{bundle.Proposals.Length}");
    return 1;
}

File.WriteAllText(
    Path.Combine(OutputRoot, "erse-bundle.json"),
    JsonSerializer.Serialize(bundle, enumOpts));

// Tampered companion: flip one byte of variantTag — verify must fail.
var tamperedProposals = bundle.Proposals
    .Select((p, i) => i == 0 ? p with { VariantTag = p.VariantTag + "-TAMPER" } : p)
    .ToImmutableArray();
var tamperedBundle = bundle with { Proposals = tamperedProposals };
bool tamperedVerifies = ErseProposalBundleSigner.Verify(tamperedBundle, ReceiptKeys.E, ReceiptKeys.N);
File.WriteAllText(
    Path.Combine(OutputRoot, "erse-bundle-tampered.json"),
    JsonSerializer.Serialize(tamperedBundle, enumOpts));
if (tamperedVerifies)
{
    Console.Error.WriteLine("kan-352|tamper-detection-failed (bundle still verifies after tamper)");
    return 1;
}

// ---------------- 2. Select axis 0 (Pacing) → sign E29 moment. ---------------

var selected = bundle.Proposals[0]; // Pacing.

string dslHash = Convert.ToHexString(Blake2bHash.Hash(
    Encoding.UTF8.GetBytes(
        $"pull-to-regenerate beat={bundle.BeatIndex} axis={selected.Axis} variant={selected.VariantTag}"),
    32).Digest);
string thumbsHash = Convert.ToHexString(Blake2bHash.Hash(
    Encoding.UTF8.GetBytes($"{bundle.BundleHashBlake2b}|{selected.ProposalHashBlake2b}"),
    32).Digest);

var unsignedMoment = CreatorTimelineMomentSigner.Assemble(
    momentIndex: 0,
    momentAtMicros: FixedMomentAtMicros,
    dslBarTextHash: dslHash,
    tasteProposalThumbsHash: thumbsHash,
    pressureTensorHash: seedHash,
    sceneGraphHash: bundle.ProposalsMerkleHashBlake2b,
    pullToRegenerateInvoked: true);
var signedMoment = CreatorTimelineMomentSigner.Sign(unsignedMoment, ReceiptKeys.D, ReceiptKeys.E, ReceiptKeys.N);

if (!CreatorTimelineMomentSigner.Verify(signedMoment, ReceiptKeys.E, ReceiptKeys.N))
{
    Console.Error.WriteLine("kan-352|moment-verify-failed");
    return 1;
}
File.WriteAllText(
    Path.Combine(OutputRoot, "creator-moment.json"),
    JsonSerializer.Serialize(signedMoment, enumOpts));

// ---------------- 3. Wrap moment in a signed creator timeline (E29). --------

var timeline = CreatorSurfaceTimelineSigner.Assemble(
    sessionId: $"session_{FixedJobId}",
    creatorId: "creator_brother",
    moments: ImmutableArray.Create(signedMoment));
var signedTimeline = CreatorSurfaceTimelineSigner.Sign(timeline, ReceiptKeys.D, ReceiptKeys.E, ReceiptKeys.N);
if (!CreatorSurfaceTimelineSigner.Verify(signedTimeline, ReceiptKeys.E, ReceiptKeys.N))
{
    Console.Error.WriteLine("kan-352|timeline-verify-failed");
    return 1;
}
File.WriteAllText(
    Path.Combine(OutputRoot, "creator-timeline.json"),
    JsonSerializer.Serialize(signedTimeline, enumOpts));

Console.WriteLine("kan-352|ok");
Console.WriteLine($"kan-352|jobId={FixedJobId}");
Console.WriteLine($"kan-352|beatIndex={FixedBeatIndex}");
Console.WriteLine($"kan-352|seedHash={seedHash}");
Console.WriteLine($"kan-352|bundleHash={bundle.BundleHashBlake2b}");
Console.WriteLine($"kan-352|merkle={bundle.ProposalsMerkleHashBlake2b}");
Console.WriteLine($"kan-352|momentHash={signedMoment.MomentHashBlake2b}");
Console.WriteLine($"kan-352|timelineHash={signedTimeline.TimelineHashBlake2b}");
foreach (var p in bundle.Proposals)
{
    Console.WriteLine($"kan-352|axis={p.Axis}|tag={p.VariantTag}|score={p.ScoreThousandths}|hash={p.ProposalHashBlake2b}");
}
return 0;
