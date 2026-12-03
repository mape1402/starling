namespace Starling.Retries;

/// <summary>Reports the application handler outcome for one selected retry candidate.</summary>
public sealed class RetryExecutionResult
{
    private RetryExecutionResult(RetryExecutionStatus status, string? reason)
    {
        Status = status;
        Reason = reason;
    }

    public RetryExecutionStatus Status { get; }

    public string? Reason { get; }

    public static RetryExecutionResult Succeeded() => new(RetryExecutionStatus.Succeeded, null);

    public static RetryExecutionResult Retryable(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new RetryExecutionResult(RetryExecutionStatus.RetryableFailure, reason);
    }

    public static RetryExecutionResult Terminal(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new RetryExecutionResult(RetryExecutionStatus.TerminalFailure, reason);
    }
}

/// <summary>Identifies a handler result without exposing application exception details.</summary>
public enum RetryExecutionStatus
{
    Succeeded,
    RetryableFailure,
    TerminalFailure
}
