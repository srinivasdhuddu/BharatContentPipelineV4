using ContentService.Services;
using SharedLibrary.HttpClients;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
using SharedLibrary.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();


// CL.8 — centralised HTTP client registration. ContentService only calls ScriptService.
builder.Services.AddBharatHttpClient(builder.Configuration, ServiceNames.Script);
    // Removed DI registration for ScriptService types for microservice decoupling
builder.Services.AddScoped<IContentGenerationService, ContentGenerationService>();

// Register PipelineService as singleton for in-memory state management
builder.Services.AddSingleton<IPipelineService, PipelineService>();

// P1.6 — SEC.5 service-token auth + role policies + non-Dev fallback policy.
builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "ContentService");

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapBharatMetrics();
app.MapControllers();
app.Run();
