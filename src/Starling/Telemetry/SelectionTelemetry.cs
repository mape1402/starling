namespace Starling;

/// <summary>Captures a completed selection attempt for application-owned telemetry adapters.</summary>
public sealed class SelectionTelemetry<TContext, TCandidate>
{
    public SelectionTelemetry(
        SelectionRequest<TContext, TCandidate> request,
        IReadOnlyList<EvaluatedCandidate<TCandidate>> eligibleCandidates,
        string? snapshotId,
        string strategy,
        SelectionTelemetryOutcome outcome,
        SelectionResult<TCandidate>? result,
        Exception? exception,
        DateTimeOffset completedAt,
        TimeSpan duration)
    {
        Request = request;
        EligibleCandidates = eligibleCandidates;
        SnapshotId = snapshotId;
        Strategy = strategy;
        Outcome = outcome;
        Result = result;
        Exception = exception;
        CompletedAt = completedAt;
        Duration = duration;
    }

    /// <summary>Gets the original workload request for adapters that need application correlation.</summary>
    public SelectionRequest<TContext, TCandidate> Request { get; }

    /// <summary>Gets the logical operation profile identifier.</summary>
    public string ProfileId => Request.ProfileId;

    /// <summary>Gets the candidate-set state scope.</summary>
    public string Scope => Request.CandidateSet.Scope;

    /// <summary>Gets the number of candidates supplied to the attempt.</summary>
    public int CandidateCount => Request.CandidateSet.Candidates.Count;

    /// <summary>Gets the immutable eligible-candidate snapshot seen by the strategy.</summary>
    public IReadOnlyList<EvaluatedCandidate<TCandidate>> EligibleCandidates { get; }

    /// <summary>Gets the number of candidates that reached the strategy.</summary>
    public int EligibleCandidateCount => EligibleCandidates.Count;

    /// <summary>Gets the stable identifier of the eligible-candidate membership snapshot, when one was produced.</summary>
    public string? SnapshotId { get; }

    /// <summary>Gets the strategy name associated with the attempt.</summary>
    public string Strategy { get; }

    /// <summary>Gets the attempt outcome.</summary>
    public SelectionTelemetryOutcome Outcome { get; }

    /// <summary>Gets the selection result when the attempt reached a result.</summary>
    public SelectionResult<TCandidate>? Result { get; }

    /// <summary>Gets the selected stable candidate identifier, if the attempt selected one.</summary>
    public string? SelectedCandidateId => Result is { HasTarget: true } result ? result.Target!.Id : null;

    /// <summary>Gets the exception that stopped the attempt, if any.</summary>
    public Exception? Exception { get; }

    /// <summary>Gets the UTC completion instant supplied by the configured time provider.</summary>
    public DateTimeOffset CompletedAt { get; }

    /// <summary>Gets the elapsed time measured by the configured time provider.</summary>
    public TimeSpan Duration { get; }
}
