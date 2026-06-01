using ApiGateway;
using ApiGateway.Auth;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using SharedLibrary.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

// Configure Kestrel to listen on port 8080 (use 0.0.0.0 for Docker)
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(8080);
});

builder.Configuration
    .AddJsonFile("ocelot.json", optional: false, reloadOnChange: true)
    .AddJsonFile($"ocelot.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true);

builder.Services.AddOcelot(builder.Configuration);

// Configure CORS for Angular dashboard on localhost:4200
builder.Services.AddCors(options => options.AddPolicy("Dashboard", policy =>
    policy.WithOrigins("http://localhost:4200", "http://dashboard")
          .AllowAnyMethod()
          .AllowAnyHeader()));

builder.Services.AddHealthChecks();

// WIRE.2 — fan-in OpenAPI documents from every microservice + serve Swagger UI at /docs.
builder.Services.AddHttpClient();
builder.Services.AddRouting();

// P1.6 — SEC.2 + SEC.5 + SEC.8 wiring (previously dead code).
//   * AddBharatGatewayAuth — Azure AD JWT validation + service-token issuer.
//   * AddBharatRateLimiting — global per-IP + per-user job-create + per-tenant.
builder.Services.AddBharatGatewayAuth(builder.Configuration);
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "ApiGateway");
builder.Services.AddBharatRateLimiting(builder.Configuration);

var app = builder.Build();

app.UseCors("Dashboard");

// P1.6 — auth + rate-limit pipeline. Order is significant:
//   UseAuthentication -> UseAuthorization -> UseBharatDownstreamHeaders ->
//   UseRateLimiter, then Ocelot proxies downstream with the stamped headers.
app.UseAuthentication();
app.UseAuthorization();
app.UseBharatDownstreamHeaders();
app.UseRateLimiter();

// Health check endpoint (anonymous — bypasses auth via top-level route).
app.MapHealthChecks("/health").AllowAnonymous();
app.MapBharatMetrics();

// WIRE.2 — Swagger UI aggregator (/docs, /openapi/index.json, /openapi/{service}.json).
app.UseRouting();
app.UseEndpoints(endpoints => endpoints.MapSwaggerAggregator());

await app.UseOcelot();
app.Run();
