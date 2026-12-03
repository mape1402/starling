namespace Starling.Retries;

/// <summary>Durably submits work for a retry-enabled Starling profile.</summary>
public interface IStarlingRetryDispatcher<TProfile, TContext>
{
    ValueTask<RetryScheduleResult> EnqueueAsync(
        TContext context,
        string idempotencyKey,
        CancellationToken cancellationToken = default);
}
