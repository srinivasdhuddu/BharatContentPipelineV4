using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace ApiGateway;

/// <summary>
/// WIRE.2 — fans-in every per-service <c>/openapi/v1.json</c> document and serves:
///
///   • <c>/openapi/index.json</c> — array of <c>{ service, route, status }</c> rows.
///     Surfaces which services are live and which failed to publish their schema.
///   • <c>/openapi/{service}.json</c> — pass-through proxy to the upstream document
///     (cached for 60 s).
///   • <c>/docs</c>             — minimal HTML page hosting Swagger UI 5.x via CDN,
///     pre-populated with a service picker.
///
/// The aggregator does NOT merge the documents into a single file (Swashbuckle's
/// document combiner produces lossy output for OpenAPI 3.1 with discriminated unions);
/// the picker lets developers switch services in-UI which preserves per-service
/// component schemas.
/// </summary>
public static class SwaggerAggregator
{
    /// <summary>Service discovery list — one row per microservice with its base URL.</summary>
    public sealed record ServiceEntry(string Name, string BaseUrl);

    /// <summary>Default discovery list pulled from <c>ocelot.json</c> downstream hosts.</summary>
    public static readonly IReadOnlyList<ServiceEntry> DefaultServices =
    [
        new("ScriptService",            "http://scriptservice:8080"),
        new("TranslationService",       "http://translationservice:8080"),
        new("VoiceService",             "http://voiceservice:8080"),
        new("BgmService",               "http://bgmservice:8080"),
        new("AssetFactoryService",      "http://assetfactoryservice:8080"),
        new("TimelineService",          "http://timelineservice:8080"),
        new("CinematicRenderService",   "http://cinematicrenderservice:8080"),
        new("SceneIntelligenceService", "http://sceneintelligenceservice:8080"),
        new("StyleService",             "http://styleservice:8080"),
        new("ContentService",           "http://contentservice:8080"),
        new("YouTubeService",           "http://youtubeservice:8080"),
        new("LabService",               "http://labservice:8080"),
        new("OrchestratorService",      "http://orchestratorservice:8080"),
        new("WorldService",             "http://worldservice:8080"),
    ];

    public static IEndpointRouteBuilder MapSwaggerAggregator(
        this IEndpointRouteBuilder endpoints,
        IReadOnlyList<ServiceEntry>? services = null)
    {
        var roster = services ?? DefaultServices;

        endpoints.MapGet("/openapi/index.json", async (HttpContext ctx, IHttpClientFactory http, ILoggerFactory lf) =>
        {
            var logger = lf.CreateLogger("SwaggerAggregator");
            var rows = new List<object>(capacity: roster.Count);

            foreach (var svc in roster)
            {
                var url = $"{svc.BaseUrl.TrimEnd('/')}/openapi/v1.json";
                string status;
                try
                {
                    using var client = http.CreateClient();
                    client.Timeout = TimeSpan.FromSeconds(3);
                    using var resp = await client.GetAsync(url, ctx.RequestAborted);
                    status = resp.IsSuccessStatusCode ? "live" : $"http-{(int)resp.StatusCode}";
                }
                catch (Exception ex)
                {
                    logger.LogDebug(ex, "OpenAPI probe failed for {Service}", svc.Name);
                    status = "unreachable";
                }
                rows.Add(new { service = svc.Name, route = $"/openapi/{svc.Name}.json", status });
            }

            await ctx.Response.WriteAsJsonAsync(rows);
        });

        endpoints.MapGet("/openapi/{service}.json", async (string service, HttpContext ctx, IHttpClientFactory http) =>
        {
            var entry = roster.FirstOrDefault(s =>
                string.Equals(s.Name, service, StringComparison.OrdinalIgnoreCase));
            if (entry is null) { ctx.Response.StatusCode = 404; return; }

            var url = $"{entry.BaseUrl.TrimEnd('/')}/openapi/v1.json";
            try
            {
                using var client = http.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(5);
                using var resp = await client.GetAsync(url, ctx.RequestAborted);
                ctx.Response.StatusCode = (int)resp.StatusCode;
                ctx.Response.ContentType = "application/json";
                if (resp.IsSuccessStatusCode)
                    await resp.Content.CopyToAsync(ctx.Response.Body, ctx.RequestAborted);
            }
            catch
            {
                ctx.Response.StatusCode = 503;
                await ctx.Response.WriteAsJsonAsync(new { service, status = "unreachable" });
            }
        });

        endpoints.MapGet("/docs", (HttpContext ctx) =>
        {
            ctx.Response.ContentType = "text/html; charset=utf-8";
            return ctx.Response.WriteAsync(BuildSwaggerUiHtml(roster));
        });

        return endpoints;
    }

    private static string BuildSwaggerUiHtml(IReadOnlyList<ServiceEntry> roster)
    {
        var urls = string.Join(",\n      ",
            roster.Select(s => $"{{ url: '/openapi/{s.Name}.json', name: '{s.Name}' }}"));
        return $$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
          <meta charset="utf-8" />
          <title>Bharat Content Pipeline V3 — API Docs</title>
          <link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/swagger-ui-dist@5/swagger-ui.css" />
          <style>body{margin:0}#swagger-ui{max-width:1200px;margin:0 auto}</style>
        </head>
        <body>
          <div id="swagger-ui"></div>
          <script src="https://cdn.jsdelivr.net/npm/swagger-ui-dist@5/swagger-ui-bundle.js"></script>
          <script>
            window.ui = SwaggerUIBundle({
              dom_id: '#swagger-ui',
              urls: [
                {{urls}}
              ],
              "urls.primaryName": "{{(roster.Count > 0 ? roster[0].Name : "")}}",
              deepLinking: true,
              tryItOutEnabled: true
            });
          </script>
        </body>
        </html>
        """;
    }
}
