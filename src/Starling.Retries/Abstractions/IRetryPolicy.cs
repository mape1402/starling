namespace Starling.Retries;

/// <summary>Determines whether a failed retry attempt is rescheduled or dead-lettered.</summary>
public interface IRetryPolicy<TProfile, TContext>
{
    RetryPolicyDecision Decide(
        RetryWorkItem<TContext> work,
        RetryFailure failure,
        DateTimeOffset now);
}
