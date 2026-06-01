using StackExchange.Redis;
using SharedLibrary.HttpClients;
using SharedLibrary.Intelligence.Cost;
using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
using TranslationService.Services;

var builder = WebApplication.CreateBuilder(args);

// Configure Kestrel to listen on all interfaces at port 8080 (for Docker)
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(8080);
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// Add CORS
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});


// Register Redis connection
builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
{
    var cfg = sp.GetRequiredService<IConfiguration>();
    var connectionString = cfg["Redis:ConnectionString"] ?? "localhost:6379";
    return ConnectionMultiplexer.Connect(connectionString);
});

builder.Services.AddScoped<ITranslationService, AzureTranslationService>();
builder.Services.AddScoped<AzureTranslationService>();

// ── COST.Bridge — producer-side cost meter (sister of ScriptService) ──
// Every successful Azure Translator call records a CostEvent and forwards a
// CostMeterRecordedEvent to OrchestratorService → ICostTrackingService rollup.
// Note: cache hits are NOT billed by Azure but currently are still counted by
// the meter (over-estimate); a COST.Refine.x batch will move emission below
// the Redis cache to count only true cache-misses.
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
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "TranslationService");

var app = builder.Build();

// Enable CORS
app.UseCors();

// Enable Swagger only in development for security
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapBharatMetrics();
app.MapControllers();
app.Run();
