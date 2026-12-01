namespace Starling;

/// <summary>Represents either a selected candidate or a controlled no-selection outcome.</summary>
public sealed class SelectionResult<TCandidate>
{
    private SelectionResult(Candidate<TCandidate>? target, string strategy, string? reason)
    {
        Target = target;
        Strategy = strategy;
        Reason = reason;
    }

    public bool HasTarget => Target is not null;

    public Candidate<TCandidate>? Target { get; }

    public string Strategy { get; }

    public string? Reason { get; }

    public static SelectionResult<TCandidate> Selected(Candidate<TCandidate> target, string strategy)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(strategy);
        return new SelectionResult<TCandidate>(target, strategy, null);
    }

    public static SelectionResult<TCandidate> NoTarget(string strategy, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(strategy);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new SelectionResult<TCandidate>(null, strategy, reason);
    }
}
