using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Narrative.Audio;
using SharedLibrary.Narrative.Conversation;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Vm;

namespace SharedLibrary.Narrative.Conducting;

/// <summary>
/// BNOS — default in-process <see cref="ICinematicConductor"/>.
///
/// <para><b>Pipeline:</b></para>
/// <list type="number">
///   <item>Validate the <see cref="ConductionRequest"/>.</item>
///   <item><b>Layer 2</b> — schedule the ENG via <see cref="INarrativeScheduler.Schedule"/>.</item>
///   <item><b>Layer 6</b> — compile beats → shots via <see cref="IPerformanceCompiler.Compile"/>
///         using the style profile resolved by <see cref="StyleProfileLoader.LoadEmbedded"/>.</item>
///   <item><b>Layer 7</b> — if a <see cref="ConversationGraph"/> is supplied, schedule its turns
///         via <see cref="IConversationScheduler.Schedule"/>. If alignments are supplied
///         (Layer 8), apply them to the graph's turns first via
///         <see cref="IPhonemeAligner.ApplyAlignmentsToTurns"/> so the schedule is
///         phoneme-true.</item>
///   <item>Sum aligned beat durations into <c>TotalDurationSeconds</c>.</item>
/// </list>
/// <para>Pure / deterministic / synchronous; wrapped in <see cref="Task.FromResult"/>
/// to match the async interface so future remote conductors are drop-in.</para>
/// </summary>
public sealed class DefaultCinematicConductor : ICinematicConductor
{
    private readonly INarrativeScheduler _narrativeScheduler;
    private readonly IPerformanceCompiler _performanceCompiler;
    private readonly IConversationScheduler _conversationScheduler;
    private readonly IPhonemeAligner _phonemeAligner;
    private readonly Func<string, StyleProfile> _styleProfileLoader;

    public DefaultCinematicConductor(
        INarrativeScheduler narrativeScheduler,
        IPerformanceCompiler performanceCompiler,
        IConversationScheduler conversationScheduler,
        IPhonemeAligner phonemeAligner,
        Func<string, StyleProfile>? styleProfileLoader = null)
    {
        _narrativeScheduler = narrativeScheduler ?? throw new ArgumentNullException(nameof(narrativeScheduler));
        _performanceCompiler = performanceCompiler ?? throw new ArgumentNullException(nameof(performanceCompiler));
        _conversationScheduler = conversationScheduler ?? throw new ArgumentNullException(nameof(conversationScheduler));
        _phonemeAligner = phonemeAligner ?? throw new ArgumentNullException(nameof(phonemeAligner));
        _styleProfileLoader = styleProfileLoader ?? StyleProfileLoader.LoadEmbedded;
    }

    /// <summary>Convenience singleton wired with all default in-process layers.</summary>
    public static readonly DefaultCinematicConductor Instance = new(
        new TopologicalNarrativeScheduler(),
        PerformanceCompiler.Instance,
        ConversationScheduler.Instance,
        PhonemeAligner.Instance);

    /// <inheritdoc />
    public Task<ExperiencePlan> ConductAsync(ConductionRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Plan);
        ArgumentNullException.ThrowIfNull(request.Beats);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.StyleProfileName);
        ct.ThrowIfCancellationRequested();

        // Layer 2 — schedule ENG.
        var slots = _narrativeScheduler.Schedule(request.Plan.Graph);

        // Layer 6 — compile beats → shots.
        var styleProfile = _styleProfileLoader(request.StyleProfileName)
            ?? throw new InvalidOperationException(
                $"Style profile '{request.StyleProfileName}' could not be resolved.");
        var shots = _performanceCompiler.Compile(request.Beats, styleProfile);

        // Layer 7+8 — conversation schedule with optional phoneme alignment.
        ConversationSchedule? schedule = null;
        if (request.ConversationGraph is { } convo)
        {
            var turnsAfterAlignment = (request.AlignmentsByTurnId is { Count: > 0 } map)
                ? _phonemeAligner.ApplyAlignmentsToTurns(convo.Turns, map)
                : convo.Turns;

            // If alignment changed any turn, rebuild the graph; otherwise reuse.
            var alignedGraph = ReferenceEquals(turnsAfterAlignment, convo.Turns)
                ? convo
                : ConversationGraph.Create(turnsAfterAlignment, convo.Edges);

            schedule = _conversationScheduler.Schedule(alignedGraph);
        }

        var totalDuration = request.Beats.Sum(b => b.DurationSeconds);

        return Task.FromResult(new ExperiencePlan(
            PlanId: request.Plan.Id,
            StyleProfileName: styleProfile.Name,
            ExecutionSlots: slots,
            Shots: shots,
            ConversationSchedule: schedule,
            TotalDurationSeconds: totalDuration));
    }
}
