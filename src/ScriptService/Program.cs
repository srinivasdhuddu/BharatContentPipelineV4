using ScriptService.Services;
using SharedLibrary.HttpClients;
using SharedLibrary.Intelligence.Cost;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHttpClient();
builder.Services.AddHealthChecks();

// Named HttpClient for Claude API


builder.Services.AddScoped<IScriptGenerationService, OpenAIScriptService>();

// ── COST.Bridge — producer-side cost meter ────────────────────────────
// Every successful AOAI / Claude call records a CostEvent into the in-memory
// ledger AND pushes a CostMeterRecordedEvent to OrchestratorService, which
// folds it into ICostTrackingService (LanguageJobId-keyed EF rollup).
// Future swap (COST.Bus): replace the HTTP forwarder with a RabbitMQ publisher
// — same Func<CostMeterRecordedEvent,CT,Task> shape, zero call-site churn.
builder.Services.AddSingleton<IPricingTable, StaticPricingTable>();
builder.Services.AddSingleton<ICostLedger, InMemoryCostLedger>();
builder.Services.AddSingleton<CostMeterHttpForwarder>();
builder.Services.AddSingleton<ICostMeter>(sp => new MeasuringCostMeter(
    sp.GetRequiredService<ICostLedger>(),
    sp.GetRequiredService<IPricingTable>(),
    sp.GetRequiredService<CostMeterHttpForwarder>().ForwardAsync));
builder.Services.AddHttpClient(CostMeterHttpForwarder.ClientName, c =>
    c.BaseAddress = new Uri(
        builder.Configuration["Services:Orchestrator"]
        ?? builder.Configuration["OrchestratorService:BaseUrl"]
        ?? "http://orchestratorservice:8080"));

// P1.6 — SEC.5 service-token auth + role policies + non-Dev fallback policy.
builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "ScriptService");

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapBharatMetrics();
app.MapControllers();
app.Run();
