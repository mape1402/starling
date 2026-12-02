namespace Starling.Strategies;

/// <summary>Selects candidates randomly in proportion to their effective weights.</summary>
public sealed class WeightedRandomStrategy<TContext, TCandidate> : ISelectionStrategy<TContext, TCandidate>
{
    private readonly IRandomSource _randomSource;

    public WeightedRandomStrategy(IRandomSource randomSource)
    {
        _randomSource = randomSource ?? throw new ArgumentNullException(nameof(randomSource));
    }

    public string Name => "weighted-random";

    public ValueTask<SelectionResult<TCandidate>> SelectAsync(SelectionContext<TContext, TCandidate> context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var totalWeight = context.Candidates.Aggregate(0L, static (total, candidate) => checked(total + candidate.EffectiveWeight));
        var remaining = _randomSource.NextInt64(totalWeight);

        foreach (var candidate in context.Candidates)
        {
            if (remaining < candidate.EffectiveWeight)
            {
                return ValueTask.FromResult(SelectionResult<TCandidate>.Selected(candidate.Candidate, Name));
            }

            remaining -= candidate.EffectiveWeight;
        }

        return ValueTask.FromResult(SelectionResult<TCandidate>.Selected(context.Candidates[^1].Candidate, Name));
    }
}
