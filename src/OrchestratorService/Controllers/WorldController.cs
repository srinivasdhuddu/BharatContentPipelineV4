using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Receipts;

namespace OrchestratorService.Controllers;

/// <summary>
/// RCOS-L5 (KAN-348) — /world living dashboard surface
/// (Ns <c>cinema.rcos.world.api</c>).
///
/// <para>
/// Aggregates every signed receipt persisted by the L1 ReceiptBus across
/// all jobs into four CinemaOS-backed panels:
/// </para>
/// <list type="number">
///   <item>Compiler performance  — <c>cinema.compiler.performance.v1</c></item>
///   <item>Stage outcomes        — <c>cinema.rcos.receipts.stage.v1</c></item>
///   <item>CinemaOS subdomains   — <c>cinema.rcos.receipts.subdomain.v1</c></item>
///   <item>Asset provider faults — <c>cinema.asset.provider.unavailable.v1</c></item>
/// </list>
///
/// <para>
/// Read-only. Walks the file bus root directly so the snapshot reflects
/// the literal content-addressed truth on disk. No mocks, no synthesis.
/// </para>
/// </summary>
[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/world")]
public sealed class WorldController : ControllerBase
{
    private const string Ns = "cinema.rcos.world.api";
    private readonly FileReceiptBus _fileBus;
    private static readonly JsonSerializerOptions ReadOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    public WorldController(FileReceiptBus fileBus)
    {
        _fileBus = fileBus;
    }

    public sealed record StagePanelRow(string Stage, int Total, int Success, int Failure);
    public sealed record SubdomainPanelRow(string Axis, int Total);
    public sealed record AssetFaultPanelRow(string Category, string ProviderId, int Total);
    public sealed record CompilerPanelRow(
        string JobId,
        string SceneId,
        string StyleProfileName,
        int BeatCount,
        int ShotCount,
        double TotalDurationSeconds,
        long DurationMs,
        string CompiledAtUtcIso);

    public sealed record WorldSnapshot(
        string Ns,
        string SnapshotAtUtcIso,
        int JobCount,
        int ReceiptCount,
        CompilerPanel Compiler,
        StagePanel Stages,
        SubdomainPanel Subdomains,
        AssetFaultPanel AssetFaults);

    public sealed record CompilerPanel(int Total, IReadOnlyList<CompilerPanelRow> Recent);
    public sealed record StagePanel(int Total, int Success, int Failure, IReadOnlyList<StagePanelRow> ByStage);
    public sealed record SubdomainPanel(int Total, IReadOnlyList<SubdomainPanelRow> ByAxis);
    public sealed record AssetFaultPanel(int Total, IReadOnlyList<AssetFaultPanelRow> ByProvider);

    /// <summary>
    /// GET /api/world — current four-panel aggregate over every signed
    /// receipt on disk. Pure read; reflects the literal file-bus state.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(WorldSnapshot), 200)]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        string root = _fileBus.RootDir;
        if (!Directory.Exists(root))
        {
            return Ok(EmptySnapshot());
        }

        int receiptCount = 0;
        var stageByName = new Dictionary<string, (int total, int success, int failure)>(StringComparer.Ordinal);
        var subdomainByAxis = new Dictionary<string, int>(StringComparer.Ordinal);
        var faultByKey = new Dictionary<(string Cat, string Provider), int>();
        var compilerRows = new List<CompilerPanelRow>();
        int compilerTotal = 0;

        var jobDirs = Directory.EnumerateDirectories(root).ToArray();
        foreach (var jobDir in jobDirs)
        {
            ct.ThrowIfCancellationRequested();
            foreach (var file in Directory.EnumerateFiles(jobDir, "*.json", SearchOption.AllDirectories))
            {
                ct.ThrowIfCancellationRequested();
                ReceiptEnvelope? env;
                try
                {
                    byte[] bytes = await System.IO.File.ReadAllBytesAsync(file, ct).ConfigureAwait(false);
                    env = JsonSerializer.Deserialize<ReceiptEnvelope>(bytes, ReadOpts);
                }
                catch (JsonException)
                {
                    continue;
                }
                if (env is null) continue;
                receiptCount++;

                switch (env.Schema)
                {
                    case "cinema.rcos.receipts.stage.v1":
                        AddStage(env, stageByName);
                        break;
                    case "cinema.rcos.receipts.subdomain.v1":
                        AddSubdomain(env, subdomainByAxis);
                        break;
                    case "cinema.asset.provider.unavailable.v1":
                        AddAssetFault(env, faultByKey);
                        break;
                    case "cinema.compiler.performance.v1":
                        compilerTotal++;
                        var row = ParseCompilerRow(env);
                        if (row is not null) compilerRows.Add(row);
                        break;
                }
            }
        }

        var stagePanel = new StagePanel(
            Total: stageByName.Values.Sum(v => v.total),
            Success: stageByName.Values.Sum(v => v.success),
            Failure: stageByName.Values.Sum(v => v.failure),
            ByStage: stageByName
                .OrderByDescending(kv => kv.Value.total)
                .Select(kv => new StagePanelRow(kv.Key, kv.Value.total, kv.Value.success, kv.Value.failure))
                .ToArray());

        var subdomainPanel = new SubdomainPanel(
            Total: subdomainByAxis.Values.Sum(),
            ByAxis: subdomainByAxis
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new SubdomainPanelRow(kv.Key, kv.Value))
                .ToArray());

        var faultPanel = new AssetFaultPanel(
            Total: faultByKey.Values.Sum(),
            ByProvider: faultByKey
                .OrderByDescending(kv => kv.Value)
                .Select(kv => new AssetFaultPanelRow(kv.Key.Cat, kv.Key.Provider, kv.Value))
                .ToArray());

        var compilerPanel = new CompilerPanel(
            Total: compilerTotal,
            Recent: compilerRows
                .OrderByDescending(r => r.CompiledAtUtcIso, StringComparer.Ordinal)
                .Take(10)
                .ToArray());

        return Ok(new WorldSnapshot(
            Ns: Ns,
            SnapshotAtUtcIso: DateTime.UtcNow.ToString("O"),
            JobCount: jobDirs.Length,
            ReceiptCount: receiptCount,
            Compiler: compilerPanel,
            Stages: stagePanel,
            Subdomains: subdomainPanel,
            AssetFaults: faultPanel));
    }

    private static void AddStage(ReceiptEnvelope env, Dictionary<string, (int total, int success, int failure)> map)
    {
        try
        {
            using var doc = JsonDocument.Parse(env.CanonicalJson);
            string stage = doc.RootElement.TryGetProperty("stage", out var s) ? s.GetString() ?? "(unknown)" : "(unknown)";
            bool success = doc.RootElement.TryGetProperty("success", out var ok) && ok.ValueKind == JsonValueKind.True;
            if (!map.TryGetValue(stage, out var cur)) cur = (0, 0, 0);
            cur.total++;
            if (success) cur.success++; else cur.failure++;
            map[stage] = cur;
        }
        catch (JsonException) { /* skip malformed sidecar */ }
    }

    private static void AddSubdomain(ReceiptEnvelope env, Dictionary<string, int> map)
    {
        try
        {
            using var doc = JsonDocument.Parse(env.CanonicalJson);
            string axis = doc.RootElement.TryGetProperty("axis", out var a) ? a.GetString() ?? "(unknown)" : "(unknown)";
            map[axis] = (map.TryGetValue(axis, out var n) ? n : 0) + 1;
        }
        catch (JsonException) { }
    }

    private static void AddAssetFault(ReceiptEnvelope env, Dictionary<(string Cat, string Provider), int> map)
    {
        try
        {
            using var doc = JsonDocument.Parse(env.CanonicalJson);
            string cat = doc.RootElement.TryGetProperty("category", out var c) ? c.GetString() ?? "(unknown)" : "(unknown)";
            string prov = doc.RootElement.TryGetProperty("providerId", out var p) ? p.GetString() ?? "(unknown)" : "(unknown)";
            var key = (cat, prov);
            map[key] = (map.TryGetValue(key, out var n) ? n : 0) + 1;
        }
        catch (JsonException) { }
    }

    private static CompilerPanelRow? ParseCompilerRow(ReceiptEnvelope env)
    {
        try
        {
            using var doc = JsonDocument.Parse(env.CanonicalJson);
            var r = doc.RootElement;
            return new CompilerPanelRow(
                JobId: r.TryGetProperty("jobId", out var j) ? j.GetString() ?? "" : "",
                SceneId: r.TryGetProperty("sceneId", out var s) ? s.GetString() ?? "" : "",
                StyleProfileName: r.TryGetProperty("styleProfileName", out var st) ? st.GetString() ?? "" : "",
                BeatCount: r.TryGetProperty("beatCount", out var bc) && bc.ValueKind == JsonValueKind.Number ? bc.GetInt32() : 0,
                ShotCount: r.TryGetProperty("shotCount", out var sc) && sc.ValueKind == JsonValueKind.Number ? sc.GetInt32() : 0,
                TotalDurationSeconds: r.TryGetProperty("totalDurationSeconds", out var td) && td.ValueKind == JsonValueKind.Number ? td.GetDouble() : 0,
                DurationMs: r.TryGetProperty("durationMs", out var dm) && dm.ValueKind == JsonValueKind.Number ? dm.GetInt64() : 0,
                CompiledAtUtcIso: r.TryGetProperty("compiledAtUtcIso", out var ci) ? ci.GetString() ?? "" : "");
        }
        catch (JsonException) { return null; }
    }

    private static WorldSnapshot EmptySnapshot() => new(
        Ns: Ns,
        SnapshotAtUtcIso: DateTime.UtcNow.ToString("O"),
        JobCount: 0,
        ReceiptCount: 0,
        Compiler: new CompilerPanel(0, Array.Empty<CompilerPanelRow>()),
        Stages: new StagePanel(0, 0, 0, Array.Empty<StagePanelRow>()),
        Subdomains: new SubdomainPanel(0, Array.Empty<SubdomainPanelRow>()),
        AssetFaults: new AssetFaultPanel(0, Array.Empty<AssetFaultPanelRow>()));
}
