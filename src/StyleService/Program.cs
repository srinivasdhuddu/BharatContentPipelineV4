using SharedLibrary.Security.ServiceAuth;
using SharedLibrary.Diagnostics;
using SharedLibrary.Style;
using StyleService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// V3.1 StyleService — stateless. N18 Phase U Wave U.5: all four
// collaborators (registry, resolver, matcher, LoRA registry) are
// registered via the canonical `AddBharatStyleSeams()` extension.
// Tenants may override any seam AFTER this call (last-wins).
builder.Services.AddBharatStyleSeams(builder.Configuration);

// P1.6 — SEC.5 service-token auth + role policies + non-Dev fallback policy.
builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);
builder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, "StyleService");

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapBharatMetrics();
app.MapControllers();
app.Run();

/// <summary>Test hook so WebApplicationFactory can pick up Program.</summary>
public partial class Program { }
