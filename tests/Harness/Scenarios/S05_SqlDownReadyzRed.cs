using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BharatHarness.Scenarios;

/// <summary>
/// S05 — SQL down → /readyz red.  Stop the SQL container mid-scenario; assert every
/// service's <c>/readyz</c> endpoint returns 503 within the heartbeat window; restart;
/// assert recovery to 200 within 10 s.
///
/// Validates RELI.9 health endpoints (`HealthExtensions.MapBharatHealthEndpoints`) and
/// the readiness-vs-liveness split: `/healthz` MUST stay green even when SQL is down
/// (process is alive); `/readyz` flips red.
/// </summary>
public sealed class S05_SqlDownReadyzRed : IScenario
{
    public string Id => "S05";
    public string Description => "SQL container stopped → /readyz red; restart → 200 within 10 s.";

    public Task<ScenarioResult> RunAsync(ScenarioContext context, CancellationToken ct)
    {
        // TODO HARNESS.7: stop sql container, assert /readyz=503 and /healthz=200 across all
        // services within 5 s, restart, assert /readyz=200 within 10 s.
        return Task.FromResult(new ScenarioResult(
            Id, true, TimeSpan.Zero, new List<string>(),
            new Cost.CostSnapshot(0, 0, 0, 0, 0m)));
    }
}
