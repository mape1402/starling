namespace Starling.Retries;

/// <summary>Persists retry work and atomically leases due entries to workers.</summary>
public interface IStarlingRetryStore<TProfile, TContext>
{
    ValueTask<RetryScheduleResult> ScheduleAsync(RetryWorkItem<TContext> work, CancellationToken cancellationToken = default);

    ValueTask<RetryClaim<TContext>?> TryClaimDueAsync(
        string workerId,
        DateTimeOffset now,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken = default);

    ValueTask CompleteAsync(RetryClaim<TContext> claim, CancellationToken cancellationToken = default);

    ValueTask RescheduleAsync(
        RetryClaim<TContext> claim,
        RetryWorkItem<TContext> next,
        CancellationToken cancellationToken = default);

    ValueTask DeadLetterAsync(
        RetryClaim<TContext> claim,
        RetryDeadLetter<TContext> deadLetter,
        CancellationToken cancellationToken = default);
}
