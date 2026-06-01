using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.Narrative.Conducting;

/// <summary>
/// BNOS — ADR-0012 chokepoint. The Cinematic Conductor.
///
/// <para>
/// Every render path that goes from a locked <see cref="Script.NarrativePlan"/>
/// to a renderable plan MUST flow through exactly one <c>ConductAsync</c> call.
/// This is the seam where Layers 2..8 (graph schedule, performance compilation,
/// conversation scheduling, phoneme alignment) are composed into a single
/// <see cref="ExperiencePlan"/>.
/// </para>
/// <para>
/// Implementations MUST be deterministic for identical inputs. The interface is
/// async so future implementations can fan out to remote services
/// (IntelligenceService, ValidationService) without changing callers.
/// </para>
/// </summary>
public interface ICinematicConductor
{
    /// <summary>Run the full conduction pipeline.</summary>
    Task<ExperiencePlan> ConductAsync(ConductionRequest request, CancellationToken ct = default);
}
