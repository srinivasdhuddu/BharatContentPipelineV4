using System;
using System.Threading;
using System.Threading.Tasks;
using OrchestratorService.Services.Narrative;
using SharedLibrary.Narrative.Conducting;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Script;
using SharedLibrary.Narrative.Vm;

namespace IntegrationTests.OrchestratorService.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — shared in-memory stubs for the
/// Conduct-and-Trace workflow. Extracted from the workflow test
/// fixture so the telemetry fixture can drive identical paths
/// without duplicating the stub surface.
/// </summary>
internal sealed class StubConductor : INarrativeChokepointClient
{
    private readonly ExperiencePlan? _result;
    private readonly Exception? _throw;
    public int Calls { get; private set; }

    public StubConductor(ExperiencePlan result) { _result = result; }
    public StubConductor(Exception throwInstead) { _throw = throwInstead; }

    public Task<ExperiencePlan> ConductAsync(ConductionRequest request, CancellationToken ct = default)
    {
        Calls++;
        if (_throw is not null) throw _throw;
        return Task.FromResult(_result!);
    }
}

internal sealed class StubPublisher : IAudienceTracePublishClient
{
    private readonly Func<int>? _written;
    private readonly Exception? _throw;
    public int Calls { get; private set; }
    public Guid LastPlanId { get; private set; }
    public Guid LastJobId  { get; private set; }

    public StubPublisher(Func<int>? written = null, Exception? throwInstead = null)
    {
        _written = written;
        _throw   = throwInstead;
    }

    public Task<int> PublishAsync(NarrativePlan plan, Guid narrativePlanId, Guid jobId, CancellationToken ct = default)
    {
        Calls++;
        LastPlanId = narrativePlanId;
        LastJobId  = jobId;
        if (_throw is not null) throw _throw;
        return Task.FromResult(_written?.Invoke() ?? 0);
    }
}
