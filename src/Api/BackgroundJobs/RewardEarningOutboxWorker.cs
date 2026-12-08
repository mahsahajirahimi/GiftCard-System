using Microsoft.Extensions.DependencyInjection;

namespace GiftCard.Api.BackgroundJobs;

public sealed class RewardEarningOutboxWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<RewardEarningOutboxWorker> _logger;

    public RewardEarningOutboxWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<RewardEarningOutboxWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();

                var processor = scope.ServiceProvider
                    .GetRequiredService<RewardEarningOutboxProcessor>();

                var processed = await processor.ProcessBatchAsync(
                    25,
                    stoppingToken);

                if (processed > 0)
                {
                    _logger.LogInformation(
                        "Processed {Count} reward outbox messages.",
                        processed);
                }
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Reward outbox processing failed.");
            }

            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(5),
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}