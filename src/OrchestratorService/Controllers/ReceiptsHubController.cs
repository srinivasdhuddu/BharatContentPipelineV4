// RCOS-L2 (KAN-350) — /hubs/receipts/{jobId} SSE live stream.
//
// Server-Sent Events (text/event-stream) so the Angular Forge surface can
// subscribe with the browser-native EventSource API — no SignalR client
// bundle required. Each emitted line is one signed ReceiptEnvelope in
// canonical JSON.
//
// Reason-trace namespace: cinema.rcos.receipts.sse

using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using OrchestratorService.Hubs;
using SharedLibrary.Receipts;

namespace OrchestratorService.Controllers;

[Authorize(Roles = BharatRoles.ViewerOrAbove)]
[ApiController]
[Route("hubs/receipts")]
public sealed class ReceiptsHubController : ControllerBase
{
    private const string Ns = "cinema.rcos.receipts.sse";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IReceiptBus _bus;
    private readonly IReceiptBroadcaster _broadcaster;
    private readonly ILogger<ReceiptsHubController> _log;

    public ReceiptsHubController(IReceiptBus bus, IReceiptBroadcaster broadcaster, ILogger<ReceiptsHubController> log)
    {
        _bus = bus;
        _broadcaster = broadcaster;
        _log = log;
    }

    /// <summary>
    /// Live SSE feed of receipts for <paramref name="jobId"/>. Replays all
    /// existing receipts on connect (canonical order), then streams new ones.
    /// Each event is `data: { ... ReceiptEnvelope ... }\n\n`.
    /// </summary>
    [HttpGet("{jobId}")]
    public async Task Stream(string jobId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(jobId))
        {
            Response.StatusCode = 400;
            await Response.WriteAsync($"{Ns}:job-id-empty", ct);
            return;
        }

        Response.StatusCode = 200;
        Response.Headers.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers.Connection = "keep-alive";
        // CORS handled by Dashboard policy in Program.cs.

        await Response.WriteAsync($": {Ns} stream open jobId={jobId}\n\n", ct);
        await Response.Body.FlushAsync(ct);

        // 1) Replay existing receipts (canonical order) so reconnecting clients
        //    don't lose history.
        var snapshot = await _bus.ListAsync(jobId, ct);
        foreach (var env in snapshot)
        {
            ct.ThrowIfCancellationRequested();
            await WriteEventAsync(env, ct);
        }

        // 2) Live tail.
        var (reader, sub) = _broadcaster.Subscribe(jobId);
        try
        {
            await foreach (var env in reader.ReadAllAsync(ct))
            {
                await WriteEventAsync(env, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Client disconnect — clean.
        }
        finally
        {
            sub.Dispose();
        }
    }

    private async Task WriteEventAsync(ReceiptEnvelope env, CancellationToken ct)
    {
        string payload = JsonSerializer.Serialize(env, JsonOpts);
        await Response.WriteAsync("event: receipt\n", ct);
        await Response.WriteAsync("data: " + payload + "\n\n", ct);
        await Response.Body.FlushAsync(ct);
    }
}
