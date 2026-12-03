namespace Starling.Retries;

/// <summary>Captures work that may no longer be retried automatically.</summary>
public sealed record RetryDeadLetter<TContext>
{
    public RetryDeadLetter(RetryWorkItem<TContext> work, string reason, DateTimeOffset failedAt)
    {
        Work = work ?? throw new ArgumentNullException(nameof(work));
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Reason = reason;
        FailedAt = failedAt;
    }

    public RetryWorkItem<TContext> Work { get; }

    public string Reason { get; }

    public DateTimeOffset FailedAt { get; }
}
