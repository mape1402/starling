namespace Starling.Strategies;

/// <summary>Samples two candidates randomly and selects the one with the lower normalized observed load.</summary>
public sealed class PowerOfTwoChoicesStrategy<TContext, TCandidate> : ISelectionStrategy<TContext, TCandidate>
{
    private readonly IRandomSource _randomSource;

    public PowerOfTwoChoicesStrategy(IRandomSource randomSource)
    {
        _randomSource = randomSource ?? throw new ArgumentNullException(nameof(randomSource));
    }

    public string Name => "power-of-two-choices";

    public ValueTask<SelectionResult<TCandidate>> SelectAsync(SelectionContext<TContext, TCandidate> context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        if (context.Candidates.Count == 1)
        {
            return ValueTask.FromResult(SelectionResult<TCandidate>.Selected(context.Candidates[0].Candidate, Name));
        }

        var firstIndex = _randomSource.NextInt32(context.Candidates.Count);
        var secondIndex = _randomSource.NextInt32(context.Candidates.Count - 1);
        secondIndex = secondIndex >= firstIndex ? secondIndex + 1 : secondIndex;

        var first = context.Candidates[firstIndex];
        var second = context.Candidates[secondIndex];
        var selected = GetScore(first) <= GetScore(second) ? first : second;
        return ValueTask.FromResult(SelectionResult<TCandidate>.Selected(selected.Candidate, Name));
    }

    private static double GetScore(EvaluatedCandidate<TCandidate> candidate) =>
        (candidate.Metrics.Load + candidate.Metrics.ActiveAssignments) / candidate.EffectiveWeight;
}
