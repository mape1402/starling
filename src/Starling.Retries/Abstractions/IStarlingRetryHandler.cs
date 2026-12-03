namespace Starling.Retries;

/// <summary>Executes application-owned work once Starling has selected a retry candidate.</summary>
public interface IStarlingRetryHandler<TProfile, TContext, TCandidate>
{
    ValueTask<RetryExecutionResult> ExecuteAsync(
        RetryExecutionContext<TProfile, TContext, TCandidate> context,
        CancellationToken cancellationToken = default);
}
