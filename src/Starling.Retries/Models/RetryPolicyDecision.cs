namespace Starling.Retries;

/// <summary>Represents a policy decision after a retry failure.</summary>
public abstract record RetryPolicyDecision
{
    protected RetryPolicyDecision()
    {
    }

    public static RetryPolicyDecision Reschedule(DateTimeOffset availableAt) => new RetryRescheduleDecision(availableAt);

    public static RetryPolicyDecision DeadLetter(string reason) => new RetryDeadLetterDecision(reason);
}

/// <summary>Schedules another attempt at the specified time.</summary>
public sealed record RetryRescheduleDecision(DateTimeOffset AvailableAt) : RetryPolicyDecision;

/// <summary>Terminates automatic retries with a durable dead-letter reason.</summary>
public sealed record RetryDeadLetterDecision : RetryPolicyDecision
{
    public RetryDeadLetterDecision(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Reason = reason;
    }

    public string Reason { get; }
}
