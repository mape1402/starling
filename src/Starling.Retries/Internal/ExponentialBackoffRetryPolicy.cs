namespace Starling.Retries.Internal;

internal sealed class ExponentialBackoffRetryPolicy<TProfile, TContext>(IRandomSource randomSource)
    : IRetryPolicy<TProfile, TContext>
{
    private const int MaximumAttempts = 5;

    public RetryPolicyDecision Decide(RetryWorkItem<TContext> work, RetryFailure failure, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(failure);

        if (work.Attempt >= MaximumAttempts)
        {
            return RetryPolicyDecision.DeadLetter($"Retry limit reached after {work.Attempt} attempts: {failure.Reason}");
        }

        var exponentialSeconds = 1 << Math.Min(work.Attempt, 5);
        var jitterMilliseconds = randomSource.NextInt32(251);
        return RetryPolicyDecision.Reschedule(now.AddSeconds(exponentialSeconds).AddMilliseconds(jitterMilliseconds));
    }
}
