namespace Starling.Retries;

/// <summary>Immutable retry work persisted by a retry store.</summary>
public sealed record RetryWorkItem<TContext>
{
    public RetryWorkItem(
        Guid id,
        string idempotencyKey,
        TContext context,
        int attempt,
        DateTimeOffset availableAt,
        string? lastFailure)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A retry id is required.", nameof(id));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);

        if (attempt < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(attempt), attempt, "Attempt cannot be negative.");
        }

        Id = id;
        IdempotencyKey = idempotencyKey;
        Context = context;
        Attempt = attempt;
        AvailableAt = availableAt;
        LastFailure = lastFailure;
    }

    public Guid Id { get; init; }

    public string IdempotencyKey { get; init; }

    public TContext Context { get; init; }

    public int Attempt { get; init; }

    public DateTimeOffset AvailableAt { get; init; }

    public string? LastFailure { get; init; }
}
