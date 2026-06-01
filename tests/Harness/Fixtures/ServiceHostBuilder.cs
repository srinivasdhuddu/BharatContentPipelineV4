using System.Collections.Generic;

namespace BharatHarness.Fixtures;

/// <summary>
/// HARNESS.1 (companion) — placeholder for the per-microservice <c>WebApplicationFactory</c>
/// orchestrator.  Wired in HARNESS.7 alongside the first real scenario.
///
/// Responsibilities (when wired):
///   • Build a <see cref="System.IServiceProvider"/> per microservice using
///     <c>WebApplicationFactory&lt;TEntryPoint&gt;</c> overrides that swap config to point at
///     the Testcontainers infra (SQL/RabbitMQ/Redis URLs) and the WireMock external
///     mocks (AOAI Chat/Image, Sarvam, YouTube upload).
///   • Expose a typed accessor: <c>fixture.GetServiceProvider(ServiceNames.Script)</c>.
///   • Disable real outbound network calls — every <c>HttpClient</c> base address is
///     redirected to WireMock; any unstubbed call returns 599 + log entry.
/// </summary>
public sealed class ServiceHostBuilder
{
    public IReadOnlyDictionary<string, object> ServiceProviders { get; } = new Dictionary<string, object>();

    public ServiceHostBuilder(HarnessFixture fixture) { _ = fixture; }
}
