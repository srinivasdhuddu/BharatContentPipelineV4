// RCOS-L6 (KAN-352) — /api/erse + pull-to-regenerate controller.
//
// Two endpoints — both pure compute + sign + persist via IReceiptBus:
//
//   POST /api/erse/propose
//       Body: { jobId, beatIndex, seedHashBlake2b }
//       Builds and signs a 4-axis ErseProposalBundle (E49) via
//       DeterministicErseProposer, persists it as a ReceiptEnvelope
//       (schema = "cinema.erse.bundle.v1"), and returns the signed
//       bundle + verifyAfterSign flag.
//
//   POST /api/erse/select
//       Body: { sessionId, creatorId, jobId, momentIndex, momentAtMicros,
//               dslBarText, sceneGraphHash, pressureTensorHash,
//               bundleHash, selectedProposalHash }
//       Assembles + signs a CreatorTimelineMoment (E29) that records
//       a pull-to-regenerate invocation. Persists as a ReceiptEnvelope
//       (schema = "cinema.ux.creator.moment.v1") so it surfaces in
//       /forge SSE + /world + /replay alongside every other receipt.
//
// Ns: cinema.rcos.ux.forge.regen

using Microsoft.AspNetCore.Authorization;
using System;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Intelligence.Erse.V1;
using SharedLibrary.Intelligence.UxCreator.V1;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Receipts;
using SharedLibrary.Security;

namespace OrchestratorService.Controllers;

[Authorize(Roles = BharatRoles.AdminOnly)]
[ApiController]
[Route("api/erse")]
public sealed class ErseController : ControllerBase
{
    private const string Ns = "cinema.rcos.ux.forge.regen";

    private readonly IReceiptBus _bus;
    private readonly IKeyProvider _keyProvider;

    public ErseController(IReceiptBus bus, IKeyProvider keyProvider)
    {
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        _keyProvider = keyProvider ?? throw new ArgumentNullException(nameof(keyProvider));
    }

    public sealed record ProposeRequest(
        string JobId,
        int BeatIndex,
        string SeedHashBlake2b);

    public sealed record ProposeResponse(
        string Ns,
        ErseProposalBundle Bundle,
        bool VerifiedAfterSign);

    public sealed record SelectRequest(
        string SessionId,
        string CreatorId,
        string JobId,
        int MomentIndex,
        long MomentAtMicros,
        string DslBarText,
        string SceneGraphHash,
        string PressureTensorHash,
        string BundleHash,
        string SelectedProposalHash);

    public sealed record SelectResponse(
        string Ns,
        CreatorTimelineMoment Moment,
        bool VerifiedAfterSign);

    [HttpPost("propose")]
    public async Task<IActionResult> Propose([FromBody] ProposeRequest req, CancellationToken ct)
    {
        if (req is null) return BadRequest(new { ns = Ns, reason = "body null" });
        if (string.IsNullOrWhiteSpace(req.JobId)) return BadRequest(new { ns = Ns, reason = "jobId empty" });
        if (req.BeatIndex < 0) return BadRequest(new { ns = Ns, reason = "beatIndex < 0" });
        if (string.IsNullOrWhiteSpace(req.SeedHashBlake2b))
            return BadRequest(new { ns = Ns, reason = "seedHashBlake2b empty" });

        var keys = _keyProvider.GetReceiptSigningKeys();
        var bundle = DeterministicErseProposer.BuildAndSign(
            jobId: req.JobId,
            beatIndex: req.BeatIndex,
            seedHashBlake2b: req.SeedHashBlake2b,
            d: keys.D, eExp: keys.E, n: keys.N);
        bool verified = ErseProposalBundleSigner.Verify(bundle, keys.E, keys.N);

        var canonical = CanonicalForEnvelope(bundle);
        var envelope = new ReceiptEnvelope(
            Schema: ErseProposalBundle.SchemaTag,
            JobId: req.JobId,
            Hash: bundle.BundleHashBlake2b,
            SignatureHex: bundle.SignatureHex,
            SignedAtUtcIso: DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            CanonicalJson: Encoding.UTF8.GetString(canonical));
        await _bus.PublishAsync(envelope, ct).ConfigureAwait(false);

        return Ok(new ProposeResponse(Ns, bundle, verified));
    }

    [HttpPost("select")]
    public async Task<IActionResult> Select([FromBody] SelectRequest req, CancellationToken ct)
    {
        if (req is null) return BadRequest(new { ns = Ns, reason = "body null" });
        if (string.IsNullOrWhiteSpace(req.JobId)) return BadRequest(new { ns = Ns, reason = "jobId empty" });
        if (string.IsNullOrWhiteSpace(req.SessionId)) return BadRequest(new { ns = Ns, reason = "sessionId empty" });
        if (string.IsNullOrWhiteSpace(req.CreatorId)) return BadRequest(new { ns = Ns, reason = "creatorId empty" });
        if (req.MomentIndex < 0) return BadRequest(new { ns = Ns, reason = "momentIndex < 0" });
        if (req.MomentAtMicros <= 0) return BadRequest(new { ns = Ns, reason = "momentAtMicros <= 0" });
        if (string.IsNullOrWhiteSpace(req.DslBarText)) return BadRequest(new { ns = Ns, reason = "dslBarText empty" });
        if (string.IsNullOrWhiteSpace(req.SceneGraphHash)) return BadRequest(new { ns = Ns, reason = "sceneGraphHash empty" });
        if (string.IsNullOrWhiteSpace(req.PressureTensorHash)) return BadRequest(new { ns = Ns, reason = "pressureTensorHash empty" });
        if (string.IsNullOrWhiteSpace(req.BundleHash)) return BadRequest(new { ns = Ns, reason = "bundleHash empty" });
        if (string.IsNullOrWhiteSpace(req.SelectedProposalHash)) return BadRequest(new { ns = Ns, reason = "selectedProposalHash empty" });

        // Compose hashes deterministically:
        //   DslBarTextHash       = blake2b(dslBarText)
        //   TasteProposalThumbs  = blake2b(bundleHash || selectedProposalHash)
        string dslHash = Blake2bHex(Encoding.UTF8.GetBytes(req.DslBarText));
        string thumbsHash = Blake2bHex(Encoding.UTF8.GetBytes(
            $"{req.BundleHash}|{req.SelectedProposalHash}"));

        var keys = _keyProvider.GetReceiptSigningKeys();
        var unsigned = CreatorTimelineMomentSigner.Assemble(
            momentIndex: req.MomentIndex,
            momentAtMicros: req.MomentAtMicros,
            dslBarTextHash: dslHash,
            tasteProposalThumbsHash: thumbsHash,
            pressureTensorHash: req.PressureTensorHash,
            sceneGraphHash: req.SceneGraphHash,
            pullToRegenerateInvoked: true);
        var signed = CreatorTimelineMomentSigner.Sign(unsigned, keys.D, keys.E, keys.N);
        bool verified = CreatorTimelineMomentSigner.Verify(signed, keys.E, keys.N);

        var canonical = CanonicalForEnvelope(signed);
        var envelope = new ReceiptEnvelope(
            Schema: CreatorTimelineMoment.SchemaTag,
            JobId: req.JobId,
            Hash: signed.MomentHashBlake2b,
            SignatureHex: signed.SignatureHex,
            SignedAtUtcIso: DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            CanonicalJson: Encoding.UTF8.GetString(canonical));
        await _bus.PublishAsync(envelope, ct).ConfigureAwait(false);

        return Ok(new SelectResponse(Ns, signed, verified));
    }

    private static byte[] CanonicalForEnvelope<T>(T value)
    {
        // Canonical JSON for envelope storage. Mirrors the camelCase
        // convention used by every other receipt envelope on the bus.
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            JsonSerializer.Serialize(w, value, opts);
        }
        return ms.ToArray();
    }

    private static string Blake2bHex(byte[] bytes)
    {
        var h = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(h.Digest);
    }
}
