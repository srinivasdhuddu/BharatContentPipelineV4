using Microsoft.Extensions.Options;
using OrchestratorService.Services.Core;

namespace OrchestratorService.Services;

/// <summary>
/// Background worker service that continuously processes pipeline tasks.
/// Responsibilities:
/// - Process scheduled retries
/// - Clean up stale jobs
/// - Monitor pipeline health
/// </summary>
public class PipelineBackgroundWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly PipelineOrchestratorSettings _settings;
    private readonly ILogger<PipelineBackgroundWorker> _logger;

    public PipelineBackgroundWorker(
        IServiceProvider serviceProvider,
        IOptions<PipelineOrchestratorSettings> settings,
        ILogger<PipelineBackgroundWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _settings = settings.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Pipeline background worker starting.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var orchestrator = scope.ServiceProvider.GetRequiredService<IPipelineOrchestratorCore>();

                // Process scheduled retries
                await orchestrator.ProcessScheduledRetriesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in pipeline background worker.");
            }

            // Wait before next check
            await Task.Delay(TimeSpan.FromSeconds(_settings.RetryCheckIntervalSeconds), stoppingToken);
        }

        _logger.LogInformation("Pipeline background worker stopping.");
    }
}
