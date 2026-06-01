// Cinema OS A.3 (KAN-10) — ComfyUI HTTP client.
//
// Real ComfyUI API surface used:
//   POST /prompt            -> { "prompt": <graph>, "client_id": <uuid> }
//   GET  /history/{prompt_id} -> per-job execution log + node outputs
//   POST /upload/image      -> multipart, used to push reference faces
//   GET  /view?filename=&type=output -> download generated PNG
//
// We poll /history (no websocket) — ComfyUI returns final nodes list once the
// graph completes. Polling interval is configurable; default 2s.

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AssetFactoryService.Services.ComfyUI;

public sealed class ComfyUiOptions
{
    public string BaseUrl { get; set; } = "http://comfyui:8188";
    public int PollIntervalMs { get; set; } = 2000;
    public int MaxWaitSeconds { get; set; } = 600;     // 10 minutes per render
    public string SdxlCheckpoint { get; set; } = "sd_xl_base_1.0.safetensors";
    public string ControlNetCanny { get; set; } = "controlnet-canny-sdxl-1.0.safetensors";
    public string IpAdapterFaceIdModel { get; set; } = "ip-adapter-faceid_sdxl.bin";
    public string IpAdapterClipVision { get; set; } = "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors";
    public string InsightFaceProvider { get; set; } = "CUDA";
    /// <summary>Output media path inside the AssetFactoryService container — saved PNGs land here.</summary>
    public string MediaBasePath { get; set; } = "/app/media";
}

public interface IComfyUiClient
{
    Task<bool> IsHealthyAsync(CancellationToken ct);
    Task<string> UploadImageAsync(byte[] image, string fileName, CancellationToken ct);
    Task<ComfyUiSubmitResult> SubmitWorkflowAsync(JsonObject workflow, CancellationToken ct);
    Task<ComfyUiOutputs> WaitForCompletionAsync(string promptId, CancellationToken ct);
    Task<byte[]> DownloadOutputAsync(string fileName, string subFolder, string type, CancellationToken ct);
}

public sealed record ComfyUiSubmitResult(string PromptId, string ClientId);
public sealed record ComfyUiImageRef(string FileName, string SubFolder, string Type);
public sealed record ComfyUiOutputs(string PromptId, IReadOnlyList<ComfyUiImageRef> Images, string? Error);

public sealed class ComfyUiClient : IComfyUiClient
{
    public const string ClientName = "ComfyUI";

    private readonly IHttpClientFactory _http;
    private readonly ComfyUiOptions _opts;
    private readonly ILogger<ComfyUiClient> _log;

    public ComfyUiClient(IHttpClientFactory http, Microsoft.Extensions.Options.IOptions<ComfyUiOptions> opts,
        ILogger<ComfyUiClient> log)
    {
        _http = http;
        _opts = opts.Value;
        _log = log;
    }

    public async Task<bool> IsHealthyAsync(CancellationToken ct)
    {
        try
        {
            using var resp = await _http.CreateClient(ClientName).GetAsync("/system_stats", ct).ConfigureAwait(false);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _log.LogInformation("ComfyUI health check failed: {Msg}", ex.Message);
            return false;
        }
    }

    public async Task<string> UploadImageAsync(byte[] image, string fileName, CancellationToken ct)
    {
        var client = _http.CreateClient(ClientName);
        using var form = new MultipartFormDataContent();
        var bytes = new ByteArrayContent(image);
        bytes.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(bytes, "image", fileName);
        form.Add(new StringContent("input"), "type");
        form.Add(new StringContent("true"), "overwrite");
        using var resp = await client.PostAsync("/upload/image", form, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        var dto = await resp.Content.ReadFromJsonAsync<UploadResponse>(cancellationToken: ct).ConfigureAwait(false);
        return dto?.Name ?? fileName;
    }

    public async Task<ComfyUiSubmitResult> SubmitWorkflowAsync(JsonObject workflow, CancellationToken ct)
    {
        var clientId = Guid.NewGuid().ToString("N");
        var body = new JsonObject
        {
            ["prompt"] = workflow,
            ["client_id"] = clientId
        };

        var client = _http.CreateClient(ClientName);
        using var resp = await client.PostAsJsonAsync("/prompt", body, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var err = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            throw new InvalidOperationException($"ComfyUI /prompt {(int)resp.StatusCode}: {err}");
        }
        using var s = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var doc = await JsonDocument.ParseAsync(s, cancellationToken: ct).ConfigureAwait(false);
        var promptId = doc.RootElement.GetProperty("prompt_id").GetString()
            ?? throw new InvalidOperationException("ComfyUI did not return prompt_id.");
        return new ComfyUiSubmitResult(promptId, clientId);
    }

    public async Task<ComfyUiOutputs> WaitForCompletionAsync(string promptId, CancellationToken ct)
    {
        var client = _http.CreateClient(ClientName);
        var deadline = DateTime.UtcNow.AddSeconds(_opts.MaxWaitSeconds);
        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var resp = await client.GetAsync($"/history/{promptId}", ct).ConfigureAwait(false);
                if (resp.IsSuccessStatusCode)
                {
                    using var s = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                    var doc = await JsonDocument.ParseAsync(s, cancellationToken: ct).ConfigureAwait(false);
                    if (doc.RootElement.TryGetProperty(promptId, out var entry))
                    {
                        // Completed: extract outputs[<nodeId>].images[]
                        var images = new List<ComfyUiImageRef>();
                        if (entry.TryGetProperty("outputs", out var outputs))
                        {
                            foreach (var node in outputs.EnumerateObject())
                            {
                                if (!node.Value.TryGetProperty("images", out var imgs)) continue;
                                foreach (var img in imgs.EnumerateArray())
                                {
                                    var fn = img.GetProperty("filename").GetString() ?? "";
                                    var sub = img.TryGetProperty("subfolder", out var sf) ? sf.GetString() ?? "" : "";
                                    var ty = img.TryGetProperty("type", out var t) ? t.GetString() ?? "output" : "output";
                                    images.Add(new ComfyUiImageRef(fn, sub, ty));
                                }
                            }
                        }
                        string? err = null;
                        if (entry.TryGetProperty("status", out var st)
                            && st.TryGetProperty("status_str", out var sts)
                            && sts.GetString() == "error")
                        {
                            err = entry.GetRawText();
                        }
                        return new ComfyUiOutputs(promptId, images, err);
                    }
                }
            }
            catch (Exception ex)
            {
                _log.LogDebug("ComfyUI poll error (will retry): {Msg}", ex.Message);
            }
            await Task.Delay(_opts.PollIntervalMs, ct).ConfigureAwait(false);
        }
        throw new TimeoutException($"ComfyUI prompt {promptId} did not complete within {_opts.MaxWaitSeconds}s.");
    }

    public async Task<byte[]> DownloadOutputAsync(string fileName, string subFolder, string type, CancellationToken ct)
    {
        var client = _http.CreateClient(ClientName);
        var qs = $"?filename={Uri.EscapeDataString(fileName)}" +
                 $"&subfolder={Uri.EscapeDataString(subFolder ?? "")}" +
                 $"&type={Uri.EscapeDataString(type ?? "output")}";
        using var resp = await client.GetAsync("/view" + qs, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
    }

    private sealed record UploadResponse(string Name, string Subfolder, string Type);
}
