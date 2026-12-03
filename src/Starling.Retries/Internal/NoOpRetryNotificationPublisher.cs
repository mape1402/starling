namespace Starling.Retries.Internal;

internal sealed class NoOpRetryNotificationPublisher : IStarlingRetryNotificationPublisher
{
    public ValueTask PublishScheduledAsync(string profileId, Guid retryId, DateTimeOffset availableAt, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
}
