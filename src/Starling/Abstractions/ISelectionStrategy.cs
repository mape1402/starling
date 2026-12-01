namespace Starling;

/// <summary>Selects a candidate from an evaluated snapshot.</summary>
public interface ISelectionStrategy<TContext, TCandidate>
{
    string Name { get; }

    ValueTask<SelectionResult<TCandidate>> SelectAsync(SelectionContext<TContext, TCandidate> context, CancellationToken cancellationToken = default);
}
