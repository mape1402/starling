namespace Starling.Retries;

/// <summary>Optionally notifies peer workers that retry work was scheduled.</summary>
public interface IStarlingRetryNotificationPublisher
{
    ValueTask PublishScheduledAsync(
        string profileId,
        Guid retryId,
        DateTimeOffset availableAt,
        CancellationToken cancellationToken = default);
}
