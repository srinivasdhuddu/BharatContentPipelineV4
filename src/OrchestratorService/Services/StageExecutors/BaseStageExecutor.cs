using SharedLibrary.Enums;
using SharedLibrary.Interfaces;

namespace OrchestratorService.Services.StageExecutors;

/// <summary>
/// Base class for all stage executors providing common functionality.
/// </summary>
public abstract class BaseStageExecutor : IPipelineStageExecutor
{
    protected readonly ILogger Logger;

    protected BaseStageExecutor(ILogger logger)
    {
        Logger = logger;
    }

    public abstract PipelineStage Stage { get; }
    public virtual bool RequiresApproval => false;

    public abstract Task<StageExecutionResult> ExecuteAsync(StageExecutionContext context, CancellationToken ct = default);

    public virtual Task<StageExecutionResult> RegenerateWithFeedbackAsync(
        StageExecutionContext context, 
        string feedback, 
        CancellationToken ct = default)
    {
        context.CustomPrompt = feedback;
        return ExecuteAsync(context, ct);
    }

    public virtual bool CanSkip(Language language, Guid jobId)
    {
        // Override in derived classes for stage-specific skip logic
        return false;
    }

    public virtual Task<bool> ValidatePrerequisitesAsync(Guid languageJobId, CancellationToken ct = default)
    {
        // Override in derived classes for stage-specific prerequisite validation
        return Task.FromResult(true);
    }

    protected static string GetErrorCode(Exception ex)
    {
        return ex switch
        {
            HttpRequestException http when http.StatusCode == System.Net.HttpStatusCode.TooManyRequests => "429",
            HttpRequestException http when http.StatusCode == System.Net.HttpStatusCode.Unauthorized => "UNAUTHORIZED",
            HttpRequestException http when http.StatusCode == System.Net.HttpStatusCode.Forbidden => "FORBIDDEN",
            HttpRequestException http when http.StatusCode == System.Net.HttpStatusCode.NotFound => "NOT_FOUND",
            HttpRequestException http when http.StatusCode == System.Net.HttpStatusCode.BadRequest => "BAD_REQUEST",
            HttpRequestException http when http.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable => "SERVICE_UNAVAILABLE",
            HttpRequestException http when http.StatusCode == System.Net.HttpStatusCode.GatewayTimeout => "GATEWAY_TIMEOUT",
            TaskCanceledException => "TIMEOUT",
            OperationCanceledException => "CANCELLED",
            _ => "EXCEPTION"
        };
    }
}
