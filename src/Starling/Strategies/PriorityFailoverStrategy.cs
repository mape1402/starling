namespace Starling.Strategies;

/// <summary>Selects the lowest-priority eligible candidate, providing deterministic failover.</summary>
public sealed class PriorityFailoverStrategy<TContext, TCandidate> : ISelectionStrategy<TContext, TCandidate>
{
    public string Name => "priority-failover";

    public ValueTask<SelectionResult<TCandidate>> SelectAsync(SelectionContext<TContext, TCandidate> context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        var selected = context.Candidates
            .OrderBy(static candidate => candidate.EffectivePriority)
            .ThenBy(static candidate => candidate.Candidate.Id, StringComparer.Ordinal)
            .First()
            .Candidate;
        return ValueTask.FromResult(SelectionResult<TCandidate>.Selected(selected, Name));
    }
}
