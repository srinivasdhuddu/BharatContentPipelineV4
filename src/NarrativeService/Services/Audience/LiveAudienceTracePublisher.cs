using System;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Narrative.Audience;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Vm;

namespace NarrativeService.Services.Audience;

/// <summary>
/// BNOS Phase I §H-4 follow-up — default in-process
/// <see cref="IAudienceTracePublisher"/>.
///
/// <para>
/// Pipeline:
/// <list type="number">
///   <item>Run <see cref="INarrativeVm.Run"/> over the supplied graph.</item>
///   <item>Hand the (graph, trajectory) pair to <see cref="AudienceTraceCollector"/>.</item>
///   <item>POST the resulting batch via <see cref="IAudienceTraceWriter.AppendBatchAsync"/>.</item>
/// </list>
/// Pure composition — no clock, no random, no IO except the writer call.
/// </para>
/// </summary>
public sealed class LiveAudienceTracePublisher : IAudienceTracePublisher
{
    private readonly INarrativeVm _vm;
    private readonly IAudienceSimulator _simulator;
    private readonly IAudienceTraceWriter _writer;

    public LiveAudienceTracePublisher(
        INarrativeVm vm,
        IAudienceSimulator simulator,
        IAudienceTraceWriter writer)
    {
        _vm        = vm        ?? throw new ArgumentNullException(nameof(vm));
        _simulator = simulator ?? throw new ArgumentNullException(nameof(simulator));
        _writer    = writer    ?? throw new ArgumentNullException(nameof(writer));
    }

    /// <inheritdoc />
    public async Task<int> PublishAsync(
        NarrativeGraph graph,
        Guid narrativePlanId,
        Guid jobId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (narrativePlanId == Guid.Empty)
            throw new ArgumentException("NarrativePlanId is required.", nameof(narrativePlanId));

        ct.ThrowIfCancellationRequested();
        var run = _vm.Run(graph);

        var items = AudienceTraceCollector.Collect(
            _simulator, graph, run.Trajectory, narrativePlanId, jobId);

        if (items.Count == 0) return 0;

        return await _writer.AppendBatchAsync(items, ct).ConfigureAwait(false);
    }
}
