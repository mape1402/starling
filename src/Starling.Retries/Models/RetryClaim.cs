namespace Starling.Retries;

/// <summary>Represents a durable retry entry exclusively leased to one worker.</summary>
public sealed record RetryClaim<TContext>
{
    public RetryClaim(RetryWorkItem<TContext> work, string token, DateTimeOffset leaseExpiresAt)
    {
        Work = work ?? throw new ArgumentNullException(nameof(work));
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        Token = token;
        LeaseExpiresAt = leaseExpiresAt;
    }

    public RetryWorkItem<TContext> Work { get; }

    public string Token { get; }

    public DateTimeOffset LeaseExpiresAt { get; }
}
