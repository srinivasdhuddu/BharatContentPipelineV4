using SharedLibrary.Enums;

namespace SharedLibrary.Interfaces;

/// <summary>
/// Interface for dispatching stage execution - abstraction layer for future RabbitMQ migration.
/// Current implementation: Hangfire
/// Future implementation: RabbitMQ
/// </summary>
public interface IExecutionDispatcher
{
    /// <summary>
    /// Dispatch the next stage for execution immediately.
    /// </summary>
    /// <param name="languageJobId">The language job to execute</param>
    void DispatchNextStage(Guid languageJobId);
    
    /// <summary>
    /// Dispatch stage execution with a delay (for retries with backoff).
    /// </summary>
    /// <param name="languageJobId">The language job to execute</param>
    /// <param name="delay">Time to wait before executing</param>
    void DispatchNextStageWithDelay(Guid languageJobId, TimeSpan delay);
    
    /// <summary>
    /// Dispatch execution for the next pending language in queue.
    /// Used for sequential language execution to prevent API throttling.
    /// </summary>
    /// <param name="jobId">The parent job ID</param>
    void DispatchNextPendingLanguage(Guid jobId);
    
    /// <summary>
    /// Schedule recurring retry processing.
    /// </summary>
    /// <param name="cronExpression">Cron expression for scheduling</param>
    void ScheduleRetryProcessing(string cronExpression);
}
