using YouTubeService.Services;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddScoped<IYouTubeUploadService, YouTubeUploadService>();

// Register HTTP client for OrchestratorService communication
builder.Services.AddHttpClient<IOrchestratorClient, OrchestratorClient>(client =>
{
    var orchestratorUrl = builder.Configuration["Services:Orchestrator"] ?? "http://localhost:5190";
    client.BaseAddress = new Uri(orchestratorUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
});

// P1.6 — SEC.5 service-token auth + role policies + non-Dev fallback policy.
builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "YouTubeService");

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapBharatMetrics();
app.MapControllers();
app.Run();
