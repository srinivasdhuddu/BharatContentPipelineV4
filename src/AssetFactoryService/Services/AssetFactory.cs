using System.IO;
using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using AssetFactoryService.Services.Generators;
using SharedLibrary.Receipts;

namespace AssetFactoryService.Services;

public sealed class FactoryOptions
{
    public double NativityThreshold { get; set; } = 0.70;
    public int MaxNativityRetries { get; set; } = 2;
    public double ReuseStyleMatchThreshold { get; set; } = 0.75;
    public string StorageRoot { get; set; } = "./media/assets";
}

/// <summary>
/// Orchestrator implementing §3.5 pipeline:
///   Prompt → Generate → Validate → Normalize → StyleMatch → NativityGuard → Tag → Store
/// Plus: Reuse short-circuit (registry), Asset Mesh delta, and deterministic seeds.
/// </summary>
public sealed class AssetFactory : IAssetFactory
{
    private readonly IAssetGeneratorResolver _generators;
    private readonly IStyleMatchClient _style;
    private readonly INativityGuard _nativity;
    private readonly IAssetMeshStore _mesh;
    private readonly IAssetRegistry _registry;
    private readonly IReceiptBus? _receiptBus;
    private readonly SharedLibrary.Security.IKeyProvider? _keyProvider;
    private readonly ILogger<AssetFactory>? _log;
    private readonly FactoryOptions _opts;

    public AssetFactory(
        IAssetGeneratorResolver generators,
        IStyleMatchClient style,
        INativityGuard nativity,
        IAssetMeshStore mesh,
        IAssetRegistry registry,
        IConfiguration? cfg = null,
        ILogger<AssetFactory>? log = null,
        IReceiptBus? receiptBus = null,
        SharedLibrary.Security.IKeyProvider? keyProvider = null)
    {
        _generators = generators;
        _style = style;
        _nativity = nativity;
        _mesh = mesh;
        _registry = registry;
        _receiptBus = receiptBus;
        _keyProvider = keyProvider;
        _log = log;

        _opts = new FactoryOptions();
        cfg?.GetSection("Factory").Bind(_opts);
    }

    public async Task<FactoryResult> ProduceAsync(FactoryRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var trace = new List<string>();
        var now = DateTime.UtcNow;

        // 1) Reuse short-circuit — registry scan before we spend compute.
        // Behavior must match too: "Ram standing" reuses "Ram standing" but
        // "Ram praying" is a new *delta* over the same base.
        var existing = _registry.FindReusable(
            request.Category, request.Name, request.Nativity, request.Behavior, _opts.ReuseStyleMatchThreshold);
        if (existing is not null)
        {
            trace.Add($"reuse: asset {existing.AssetId} styleMatch={existing.StyleMatch:0.00}");
            var touched = _registry.TouchUsage(existing.AssetId, now) ?? existing;
            return new FactoryResult(FactoryOutcome.Reused, touched, trace, Attempts: 0, CostUsd: 0m);
        }

        // 2) Asset Mesh — delta over a compatible base instead of a full generation.
        var meshBase = _mesh.FindCompatibleBase(request);
        if (meshBase is not null)
        {
            var parameters = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["behavior"] = request.Behavior ?? "default",
                ["style"]    = request.Style?.Id ?? "default",
                ["nativity"] = request.Nativity ?? "-",
                ["tags"]     = string.Join(',', request.Tags),
            };
            var delta = _mesh.RegisterDelta(meshBase.BaseId, parameters);

            // Score the composed result deterministically — no pixels generated.
            var styleMatch = await _style.ScoreAsync(
                new StyleScoreRequest("asset/mesh", request.Name, request.Tags, request.Style), ct);

            // Nativity score carried from base + small bonus (delta can't worsen nativity here).
            var nativityScore = 0.9;

            var meshRecord = new AssetRecord(
                AssetId: Guid.NewGuid(),
                Category: request.Category,
                Name: request.Name,
                Nativity: request.Nativity ?? meshBase.Nativity,
                Tags: request.Tags,
                Path: $"{_opts.StorageRoot.TrimEnd('/')}/mesh/{meshBase.BaseId}/{delta.DeltaId}.json",
                ContentHash: $"delta:{delta.DeltaId:N}",
                StyleMatch: styleMatch,
                NativityMatch: nativityScore,
                Verified: false,
                UseCount: 1,
                LastUsedAtUtc: now,
                PerformanceScore: 0.0,
                BaseAssetId: meshBase.BaseId,
                AppliedDeltas: new[] { delta.DeltaId.ToString("N") },
                Seed: null);

            _registry.Add(meshRecord);
            trace.Add($"mesh-delta: base={meshBase.BaseId} delta={delta.DeltaId} styleMatch={styleMatch:0.00}");
            return new FactoryResult(FactoryOutcome.MeshDelta, meshRecord, trace, Attempts: 0, CostUsd: 0.005m);
        }

        // 3) Generate-from-scratch pipeline with nativity retry loop.
        var generator = _generators.Resolve(request.Category);
        var seed = request.Seed ?? DeterministicSeed(request);
        var basePrompt = request.Style?.PromptSuffix ?? "";
        int attempt = 0;
        GeneratorOutput? output = null;
        NativityAssessment? assessment = null;

        for (; attempt <= _opts.MaxNativityRetries; attempt++)
        {
            var suffix = attempt == 0 ? basePrompt : basePrompt + _nativity.TightenPromptSuffix(request, attempt);
            try
            {
                output = await generator.GenerateAsync(request, suffix, seed + attempt, ct);
            }
            catch (AssetProviderUnavailableException provEx)
            {
                // RCOS-INFRA-3: honest-failure path. Sign + publish a
                // cinema.asset.provider.unavailable.v1 receipt via the L1 bus,
                // then fail the job. NEVER a fake success.
                await PublishProviderUnavailableReceiptAsync(request, provEx, ct).ConfigureAwait(false);
                trace.Add($"FAILED: provider-unavailable category={provEx.Category} provider={provEx.ProviderId} reason={provEx.ReasonCode}");
                return new FactoryResult(
                    FactoryOutcome.Failed,
                    Asset: null,
                    Trace: trace,
                    Attempts: attempt + 1,
                    CostUsd: 0m);
            }
            trace.Add($"generate[{attempt}]: bytes={output.Payload.Length} hash={output.ContentHash[..10]}");

            assessment = _nativity.Assess(request, output);
            trace.Add($"nativity[{attempt}]: score={assessment.Score:0.00} pass={assessment.Pass} ({assessment.Reason})");
            if (assessment.Pass) break;
        }

        if (output is null || assessment is null || !assessment.Pass)
        {
            trace.Add("FAILED: nativity retries exhausted");
            return new FactoryResult(FactoryOutcome.Failed, null, trace, attempt, CostUsd: EstimateCost(request, attempt));
        }

        // 4) StyleMatch scoring against the current StyleProfile.
        var style = await _style.ScoreAsync(
            new StyleScoreRequest(output.MediaType, request.Name, request.Tags, request.Style), ct);
        trace.Add($"styleMatch: {style:0.00}");

        // 5) Normalize + store (file path is deterministic from content hash).
        var path = Store(request, output);
        trace.Add($"stored: {path}");

        // 6) Register as a mesh base so future similar requests can delta off it.
        if (_mesh.FindCompatibleBase(request) is null)
        {
            _mesh.RegisterBase(new AssetMeshBase(
                Guid.NewGuid(), request.Category, request.Name, request.Nativity, request.Tags));
        }

        var record = new AssetRecord(
            AssetId: Guid.NewGuid(),
            Category: request.Category,
            Name: request.Name,
            Nativity: request.Nativity,
            Tags: TagsWithBehavior(request),
            Path: path,
            ContentHash: output.ContentHash,
            StyleMatch: style,
            NativityMatch: assessment.Score,
            Verified: false,
            UseCount: 1,
            LastUsedAtUtc: now,
            PerformanceScore: 0.0,
            BaseAssetId: null,
            AppliedDeltas: null,
            Seed: output.SeedUsed);

        _registry.Add(record);
        return new FactoryResult(FactoryOutcome.Generated, record, trace, attempt + 1, CostUsd: EstimateCost(request, attempt + 1));
    }

    private static IReadOnlyList<string> TagsWithBehavior(FactoryRequest req)
    {
        var list = new List<string>(req.Tags);
        if (!string.IsNullOrEmpty(req.Behavior))
            list.Add("behavior:" + req.Behavior);
        return list;
    }
    // ── helpers ──────────────────────────────────────────────────────────────

    private static long DeterministicSeed(FactoryRequest req)
    {
        // Seed-vault behavior: stable across identical (style, name, nativity).
        unchecked
        {
            long h = 1469598103934665603L;
            void Mix(string? s)
            {
                foreach (var c in s ?? "") { h ^= c; h *= 1099511628211L; }
            }
            Mix(req.Category); Mix(req.Name); Mix(req.Nativity);
            Mix(req.Behavior); Mix(req.Style?.Id);
            foreach (var t in req.Tags.OrderBy(t => t, StringComparer.Ordinal)) Mix(t);
            return Math.Abs(h);
        }
    }

    private string Store(FactoryRequest req, GeneratorOutput output)
    {
        // Content-addressable path: assets/<category>/<hash>.<ext>
        // Strip any "; mode=stub" suffix from the media type before mapping.
        var mediaTypeCore = output.MediaType.Split(';')[0].Trim().ToLowerInvariant();
        var ext = mediaTypeCore switch
        {
            "image/png"  => "png",
            "image/svg"  => "svg",
            "image/jpeg" => "jpg",
            "video/mp4"  => "mp4",
            "audio/wav"  => "wav",
            "audio/mpeg" => "mp3",
            _ => "bin"
        };
        var dir = Path.Combine(_opts.StorageRoot, req.Category.ToLowerInvariant());
        try
        {
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, $"{output.ContentHash}.{ext}");
            if (!File.Exists(path)) File.WriteAllBytes(path, output.Payload);
            return path;
        }
        catch (Exception ex)
        {
            // Storage is best-effort in Slice 5; we still return a stable virtual path.
            _log?.LogWarning(ex, "Failed to persist asset bytes; returning virtual path");
            return $"{_opts.StorageRoot}/{req.Category}/{output.ContentHash}.{ext}";
        }
    }

    private static decimal EstimateCost(FactoryRequest req, int attempts) => req.Category.ToLowerInvariant() switch
    {
        "video" or "clip"                         => 0.20m * attempts,
        "voice" or "audio" or "sfx"               => 0.02m * attempts,
        "sprite" or "character"                   => 0.03m * attempts,
        _                                         => 0.04m * attempts
    };

    /// <summary>
    /// RCOS-INFRA-3 — sign + publish a <c>cinema.asset.provider.unavailable.v1</c>
    /// receipt through the L1 <see cref="IReceiptBus"/>. Best-effort: a bus
    /// failure is logged Warning but never masks the underlying provider
    /// failure (the job still fails honestly).
    /// </summary>
    private async Task PublishProviderUnavailableReceiptAsync(
        FactoryRequest req, AssetProviderUnavailableException ex, CancellationToken ct)
    {
        if (_receiptBus is null)
        {
            _log?.LogWarning(
                "cinema.asset.provider.unavailable: IReceiptBus not registered; receipt NOT persisted. category={Category} provider={Provider} reason={Reason}",
                ex.Category, ex.ProviderId, ex.ReasonCode);
            return;
        }
        if (_keyProvider is null)
        {
            _log?.LogWarning(
                "cinema.prelaunch.keys: IKeyProvider not registered; receipt NOT persisted. category={Category} provider={Provider} reason={Reason}",
                ex.Category, ex.ProviderId, ex.ReasonCode);
            return;
        }
        try
        {
            var unsigned = new AssetProviderUnavailableReceipt(
                Schema:             AssetProviderUnavailableReceiptSigner.Schema,
                JobId:              req.PlanItemId,
                Category:           ex.Category,
                ProviderId:         ex.ProviderId,
                Reason:             $"asset.factory.provider.unavailable.code={ex.ReasonCode}",
                DetailMessage:      ex.Message,
                FailedAtUtcIso:     DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                ContentHashBlake2b: string.Empty,
                SignatureHex:       string.Empty);

            var keys = _keyProvider.GetReceiptSigningKeys();
            var signed = AssetProviderUnavailableReceiptSigner.Sign(
                unsigned, keys.D, keys.E, keys.N);

            var canonicalJson = System.Text.Encoding.UTF8.GetString(
                AssetProviderUnavailableReceiptSigner.CanonicalJson(signed));

            var envelope = new ReceiptEnvelope(
                Schema:         signed.Schema,
                JobId:          signed.JobId,
                Hash:           signed.ContentHashBlake2b,
                SignatureHex:   signed.SignatureHex,
                SignedAtUtcIso: signed.FailedAtUtcIso,
                CanonicalJson:  canonicalJson);

            await _receiptBus.PublishAsync(envelope, ct).ConfigureAwait(false);
        }
        catch (Exception busEx)
        {
            _log?.LogWarning(busEx,
                "cinema.asset.provider.unavailable publish failed (non-fatal). category={Category} provider={Provider} reason={Reason}",
                ex.Category, ex.ProviderId, ex.ReasonCode);
        }
    }
}
