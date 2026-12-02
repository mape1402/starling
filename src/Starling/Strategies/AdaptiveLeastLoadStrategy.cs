namespace Starling.Strategies;

/// <summary>Selects the candidate with the best capacity-normalized composite health score.</summary>
public sealed class AdaptiveLeastLoadStrategy<TContext, TCandidate> : ISelectionStrategy<TContext, TCandidate>
{
    public string Name => "adaptive-least-load";

    public ValueTask<SelectionResult<TCandidate>> SelectAsync(SelectionContext<TContext, TCandidate> context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        var selected = context.Candidates
            .OrderBy(static candidate => GetScore(candidate))
            .ThenBy(static candidate => candidate.Candidate.Id, StringComparer.Ordinal)
            .First()
            .Candidate;
        return ValueTask.FromResult(SelectionResult<TCandidate>.Selected(selected, Name));
    }

    private static double GetScore(EvaluatedCandidate<TCandidate> candidate)
    {
        var metrics = candidate.Metrics;
        return (metrics.Load + metrics.ActiveAssignments + (metrics.LatencyMilliseconds / 100d) + (metrics.ErrorRate * 100d)) / candidate.EffectiveWeight;
    }
}
