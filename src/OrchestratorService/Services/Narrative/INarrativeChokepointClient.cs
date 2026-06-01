using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Narrative.Conducting;

namespace OrchestratorService.Services.Narrative;

/// <summary>
/// BNOS Commit 7c — Orchestrator-side adapter for the
/// <see cref="ICinematicConductor"/> chokepoint exposed by NarrativeService
/// (per ADR-0012). All Script→Timeline traffic must flow through this adapter
/// so the orchestrator never speaks to layer-2..8 schedulers / compilers
/// directly. Today this is wired but not yet inserted into the stage machine
/// (Commit 7d will flip the switch).
/// </summary>
public interface INarrativeChokepointClient
{
    /// <summary>
    /// POST <c>/api/conductor/conduct</c> on NarrativeService.
    /// Throws <see cref="System.Net.Http.HttpRequestException"/> on non-2xx.
    /// </summary>
    Task<ExperiencePlan> ConductAsync(ConductionRequest request, CancellationToken ct = default);
}
