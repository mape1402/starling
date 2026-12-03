namespace Starling.Retries;

/// <summary>Provider-neutral retry lifecycle event safe for telemetry adapters.</summary>
public sealed record RetryTelemetry(
    string ProfileId,
    Guid RetryId,
    int Attempt,
    RetryTelemetryOutcome Outcome,
    string? Reason,
    DateTimeOffset OccurredAt);

/// <summary>Identifies the retry lifecycle transition emitted to telemetry.</summary>
public enum RetryTelemetryOutcome
{
    Scheduled,
    Claimed,
    Succeeded,
    Rescheduled,
    DeadLettered
}
