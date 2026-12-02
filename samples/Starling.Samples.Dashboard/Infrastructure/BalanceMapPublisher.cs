namespace Starling.Samples.Dashboard.Infrastructure;

public sealed class BalanceMapPublisher(BalanceMapStore store) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(750));

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            store.Publish();
        }
    }
}
