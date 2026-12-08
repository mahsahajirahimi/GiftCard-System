using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GiftCard.Api.BackgroundJobs;

public sealed class RewardRedemptionReleaseOutboxWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<RewardRedemptionReleaseOutboxWorker> _logger;

    public RewardRedemptionReleaseOutboxWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<RewardRedemptionReleaseOutboxWorker> logger)
    {
        _scopeFactory = scopeFactory
            ?? throw new ArgumentNullException(nameof(scopeFactory));

        _logger = logger
            ?? throw new ArgumentNullException(nameof(logger));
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
                    .GetRequiredService<RewardRedemptionReleaseOutboxProcessor>();

                var processed = await processor.ProcessBatchAsync(
                    25,
                    stoppingToken);

                if (processed > 0)
                {
                    _logger.LogInformation(
                        "Released loyalty reservations for {Count} cancelled orders.",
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
                    "Loyalty cancellation outbox processing failed.");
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