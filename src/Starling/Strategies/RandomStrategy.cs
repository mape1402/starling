namespace Starling.Strategies;

/// <summary>Selects an eligible candidate uniformly at random.</summary>
public sealed class RandomStrategy<TContext, TCandidate> : ISelectionStrategy<TContext, TCandidate>
{
    private readonly IRandomSource _randomSource;

    public RandomStrategy(IRandomSource randomSource)
    {
        _randomSource = randomSource ?? throw new ArgumentNullException(nameof(randomSource));
    }

    public string Name => "random";

    public ValueTask<SelectionResult<TCandidate>> SelectAsync(SelectionContext<TContext, TCandidate> context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        var selected = context.Candidates[_randomSource.NextInt32(context.Candidates.Count)].Candidate;
        return ValueTask.FromResult(SelectionResult<TCandidate>.Selected(selected, Name));
    }
}
