namespace Starling.Retries;

/// <summary>Reports whether retry work was newly persisted or already known by idempotency key.</summary>
public sealed record RetryScheduleResult
{
    public RetryScheduleResult(Guid retryId, bool isNew)
    {
        if (retryId == Guid.Empty)
        {
            throw new ArgumentException("A retry id is required.", nameof(retryId));
        }

        RetryId = retryId;
        IsNew = isNew;
    }

    public Guid RetryId { get; }

    public bool IsNew { get; }
}
