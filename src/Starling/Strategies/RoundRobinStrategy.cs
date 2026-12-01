namespace Starling.Strategies;

/// <summary>Selects candidates in stable identifier order and rotates through the snapshot.</summary>
public sealed class RoundRobinStrategy<TContext, TCandidate> : ISelectionStrategy<TContext, TCandidate>
{
    private const int MaximumStateRetries = 64;
    private readonly ISelectionStateStore _stateStore;

    public RoundRobinStrategy(ISelectionStateStore stateStore)
    {
        _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
    }

    public string Name => "round-robin";

    public async ValueTask<SelectionResult<TCandidate>> SelectAsync(SelectionContext<TContext, TCandidate> context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var stateKey = new SelectionStateKey(context.Request.ProfileId, Name, context.Request.CandidateSet.Scope);

        for (var attempt = 0; attempt < MaximumStateRetries; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var persisted = await _stateStore.GetAsync<RoundRobinSelectionState>(stateKey, cancellationToken).ConfigureAwait(false);
            var nextIndex = persisted?.Value.SnapshotId == context.SnapshotId
                ? persisted.Value.NextIndex % context.Candidates.Count
                : 0;

            var selected = context.Candidates[nextIndex].Candidate;
            var nextState = new RoundRobinSelectionState(context.SnapshotId, (nextIndex + 1) % context.Candidates.Count);

            if (await _stateStore.TrySetAsync(stateKey, persisted?.Version, nextState, cancellationToken).ConfigureAwait(false))
            {
                return SelectionResult<TCandidate>.Selected(selected, Name);
            }
        }

        throw new InvalidOperationException($"Unable to update round-robin state for profile '{context.Request.ProfileId}' and scope '{context.Request.CandidateSet.Scope}' after {MaximumStateRetries} attempts.");
    }
}
