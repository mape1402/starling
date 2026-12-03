namespace Starling.Retries;

/// <summary>Describes why a retry attempt could not complete.</summary>
public sealed record RetryFailure
{
    public RetryFailure(RetryFailureKind kind, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Kind = kind;
        Reason = reason;
    }

    public RetryFailureKind Kind { get; }

    public string Reason { get; }
}

/// <summary>Classifies retry failures for profile policies and telemetry.</summary>
public enum RetryFailureKind
{
    NoTarget,
    HandlerReturnedRetryable,
    HandlerThrew,
    ReservationLost
}
