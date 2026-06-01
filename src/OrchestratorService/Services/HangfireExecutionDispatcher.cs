using Hangfire;
using OrchestratorService.Services.Core;
using SharedLibrary.Interfaces;

namespace OrchestratorService.Services;

/// <summary>
/// Hangfire-based implementation of IExecutionDispatcher.
/// This can be replaced with RabbitMQ in the future without changing the orchestrator.
/// </summary>
public class HangfireExecutionDispatcher : IExecutionDispatcher
{
    private readonly IBackgroundJobClient _hangfire;
    private readonly IRecurringJobManager _recurringJobs;
    private readonly ILogger<HangfireExecutionDispatcher> _logger;

    public HangfireExecutionDispatcher(
        IBackgroundJobClient hangfire,
        IRecurringJobManager recurringJobs,
        ILogger<HangfireExecutionDispatcher> logger)
    {
        _hangfire = hangfire;
        _recurringJobs = recurringJobs;
        _logger = logger;
    }

    /// <summary>
    /// Dispatch immediate execution of the next stage for a language job.
    /// </summary>
    public void DispatchNextStage(Guid languageJobId)
    {
        _logger.LogDebug("Dispatching next stage execution. LanguageJobId={LanguageJobId}", languageJobId);
        
        _hangfire.Enqueue<IPipelineOrchestratorCore>(
            o => o.ExecuteNextStageAsync(languageJobId, CancellationToken.None));
    }

    /// <summary>
    /// Dispatch delayed execution for retries with backoff.
    /// </summary>
    public void DispatchNextStageWithDelay(Guid languageJobId, TimeSpan delay)
    {
        _logger.LogDebug("Scheduling delayed stage execution. LanguageJobId={LanguageJobId}, Delay={Delay}", 
            languageJobId, delay);
        
        _hangfire.Schedule<IPipelineOrchestratorCore>(
            o => o.ExecuteNextStageAsync(languageJobId, CancellationToken.None),
            delay);
    }

    /// <summary>
    /// Dispatch execution for the next pending language in the sequential queue.
    /// This is key for preventing API throttling - only ONE language runs at a time.
    /// </summary>
    public void DispatchNextPendingLanguage(Guid jobId)
    {
        _logger.LogDebug("Dispatching next pending language. JobId={JobId}", jobId);
        
        _hangfire.Enqueue<IPipelineOrchestratorCore>(
            o => o.ProcessNextPendingLanguageAsync(jobId, CancellationToken.None));
    }

    /// <summary>
    /// Schedule recurring retry processing job.
    /// </summary>
    public void ScheduleRetryProcessing(string cronExpression)
    {
        _logger.LogInformation("Scheduling retry processing. Cron={Cron}", cronExpression);
        
        _recurringJobs.AddOrUpdate<IPipelineOrchestratorCore>(
            "process-scheduled-retries",
            o => o.ProcessScheduledRetriesAsync(CancellationToken.None),
            cronExpression);
    }
}
