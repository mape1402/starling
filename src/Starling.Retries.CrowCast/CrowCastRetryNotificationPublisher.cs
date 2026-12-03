namespace Starling.Retries;

/// <summary>Publishes advisory retry wake messages without affecting durable retry state.</summary>
public sealed class CrowCastRetryNotificationPublisher(global::CrowCast.ICrowCast crowCast)
    : IStarlingRetryNotificationPublisher
{
    public ValueTask PublishScheduledAsync(
        string profileId,
        Guid retryId,
        DateTimeOffset availableAt,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        if (retryId == Guid.Empty)
        {
            throw new ArgumentException("A retry id is required.", nameof(retryId));
        }

        return crowCast.PublishToAllAsync(new StarlingRetryScheduled(profileId, retryId, availableAt), cancellationToken);
    }
}
