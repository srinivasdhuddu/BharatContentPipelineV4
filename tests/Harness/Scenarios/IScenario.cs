using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BharatHarness.Cost;
using BharatHarness.Determinism;
using BharatHarness.Fixtures;

namespace BharatHarness.Scenarios;

/// <summary>
/// HARNESS.6 — contract for one harness scenario.
///
/// A scenario is a single-method script-locked-to-final-MP4 walk-through against the
/// real microservice DI graphs (boot via <see cref="HarnessFixture"/>) with all external
/// dependencies mocked.  Returns a <see cref="ScenarioResult"/> bundling artefact paths
/// + the cost ledger snapshot + duration.
///
/// Determinism contract: every scenario MUST take its <see cref="IClock"/> + RNG seed
/// from <see cref="ScenarioContext"/>; running the same scenario twice MUST produce
/// byte-identical artefacts (HARNESS.9).
/// </summary>
public interface IScenario
{
    /// <summary>Stable id — used for log scoping, cost-ledger keying, and CLI dispatch.</summary>
    string Id { get; }

    /// <summary>One-line description shown in the dashboard UI.</summary>
    string Description { get; }

    Task<ScenarioResult> RunAsync(ScenarioContext context, CancellationToken ct);
}

public sealed record ScenarioContext(
    HarnessFixture Fixture,
    IClock Clock,
    DeterministicRandom Random,
    CostLedger Cost,
    string ArtefactRoot);

public sealed record ScenarioResult(
    string ScenarioId,
    bool Success,
    TimeSpan Duration,
    IReadOnlyList<string> Artefacts,
    CostSnapshot CostSnapshot,
    string? FailureReason = null);
