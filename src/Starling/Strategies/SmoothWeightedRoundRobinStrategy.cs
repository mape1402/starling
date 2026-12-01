namespace Starling.Strategies;

/// <summary>Distributes selections smoothly according to effective candidate weights.</summary>
public sealed class SmoothWeightedRoundRobinStrategy<TContext, TCandidate> : ISelectionStrategy<TContext, TCandidate>
{
    private const int MaximumStateRetries = 64;
    private readonly ISelectionStateStore _stateStore;

    public SmoothWeightedRoundRobinStrategy(ISelectionStateStore stateStore)
    {
        _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
    }

    public string Name => "smooth-weighted-round-robin";

    public async ValueTask<SelectionResult<TCandidate>> SelectAsync(SelectionContext<TContext, TCandidate> context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var stateKey = new SelectionStateKey(context.Request.ProfileId, Name, context.Request.CandidateSet.Scope);

        for (var attempt = 0; attempt < MaximumStateRetries; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var persisted = await _stateStore.GetAsync<SmoothWeightedRoundRobinSelectionState>(stateKey, cancellationToken).ConfigureAwait(false);
            var previousWeights = persisted?.Value.SnapshotId == context.SnapshotId
                ? persisted.Value.CurrentWeights
                : new Dictionary<string, long>(StringComparer.Ordinal);

            var currentWeights = new Dictionary<string, long>(StringComparer.Ordinal);
            EvaluatedCandidate<TCandidate>? selected = null;
            long highestWeight = long.MinValue;
            long totalWeight = 0;

            foreach (var candidate in context.Candidates)
            {
                totalWeight = checked(totalWeight + candidate.EffectiveWeight);
                previousWeights.TryGetValue(candidate.Candidate.Id, out var previousWeight);
                var currentWeight = checked(previousWeight + candidate.EffectiveWeight);
                currentWeights[candidate.Candidate.Id] = currentWeight;

                if (selected is null || currentWeight > highestWeight)
                {
                    selected = candidate;
                    highestWeight = currentWeight;
                }
            }

            currentWeights[selected!.Candidate.Id] = checked(currentWeights[selected.Candidate.Id] - totalWeight);
            var nextState = new SmoothWeightedRoundRobinSelectionState(context.SnapshotId, currentWeights);

            if (await _stateStore.TrySetAsync(stateKey, persisted?.Version, nextState, cancellationToken).ConfigureAwait(false))
            {
                return SelectionResult<TCandidate>.Selected(selected.Candidate, Name);
            }
        }

        throw new InvalidOperationException($"Unable to update weighted round-robin state for profile '{context.Request.ProfileId}' and scope '{context.Request.CandidateSet.Scope}' after {MaximumStateRetries} attempts.");
    }
}
