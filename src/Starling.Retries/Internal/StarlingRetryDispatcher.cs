namespace Starling.Retries.Internal;

internal sealed class StarlingRetryDispatcher<TProfile, TContext>(
    IStarlingRetryStore<TProfile, TContext> store,
    IStarlingRetryWakeSignal wakeSignal,
    IStarlingRetryNotificationPublisher notificationPublisher,
    RetryTelemetryPublisher telemetryPublisher,
    TimeProvider timeProvider)
    : IStarlingRetryDispatcher<TProfile, TContext>
{
    private static readonly string ProfileId = typeof(TProfile).FullName!;

    public async ValueTask<RetryScheduleResult> EnqueueAsync(TContext context, string idempotencyKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        cancellationToken.ThrowIfCancellationRequested();

        var work = new RetryWorkItem<TContext>(Guid.NewGuid(), idempotencyKey, context, 0, timeProvider.GetUtcNow(), null);
        var scheduled = await store.ScheduleAsync(work, cancellationToken).ConfigureAwait(false);
        if (!scheduled.IsNew)
        {
            return scheduled;
        }

        await telemetryPublisher.PublishAsync(ProfileId, scheduled.RetryId, work.Attempt, RetryTelemetryOutcome.Scheduled, null, cancellationToken).ConfigureAwait(false);
        wakeSignal.Pulse();
        await notificationPublisher.PublishScheduledAsync(ProfileId, scheduled.RetryId, work.AvailableAt, cancellationToken).ConfigureAwait(false);
        return scheduled;
    }
}
