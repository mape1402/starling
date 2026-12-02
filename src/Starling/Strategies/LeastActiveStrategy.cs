namespace Starling.Strategies;

/// <summary>Selects the candidate with the fewest observed active assignments.</summary>
public sealed class LeastActiveStrategy<TContext, TCandidate> : ISelectionStrategy<TContext, TCandidate>
{
    public string Name => "least-active";

    public ValueTask<SelectionResult<TCandidate>> SelectAsync(SelectionContext<TContext, TCandidate> context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        var selected = context.Candidates
            .OrderBy(static candidate => candidate.Metrics.ActiveAssignments)
            .ThenBy(static candidate => candidate.Candidate.Id, StringComparer.Ordinal)
            .First()
            .Candidate;
        return ValueTask.FromResult(SelectionResult<TCandidate>.Selected(selected, Name));
    }
}
