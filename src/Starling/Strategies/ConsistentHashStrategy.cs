using Starling.Internal;

namespace Starling.Strategies;

/// <summary>Selects the first weighted virtual node clockwise from the workload key on a consistent-hash ring.</summary>
public sealed class ConsistentHashStrategy<TContext, TCandidate> : ISelectionStrategy<TContext, TCandidate>
{
    private const int VirtualNodesPerWeightUnit = 32;
    private const int MaximumVirtualNodesPerCandidate = 1024;

    public string Name => "consistent-hash";

    public ValueTask<SelectionResult<TCandidate>> SelectAsync(SelectionContext<TContext, TCandidate> context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var lowestWeight = context.Candidates.Min(static candidate => candidate.EffectiveWeight);
        var ring = new List<RingEntry>();

        foreach (var candidate in context.Candidates)
        {
            var ratio = candidate.EffectiveWeight / (double)lowestWeight;
            var virtualNodeCount = (int)Math.Clamp(Math.Ceiling(ratio * VirtualNodesPerWeightUnit), 1d, (double)MaximumVirtualNodesPerCandidate);

            for (var replica = 0; replica < virtualNodeCount; replica++)
            {
                ring.Add(new RingEntry(StableHash.Of($"{candidate.Candidate.Id}\u001F{replica}"), candidate));
            }
        }

        var orderedRing = ring
            .OrderBy(static entry => entry.Position)
            .ThenBy(static entry => entry.Candidate.Candidate.Id, StringComparer.Ordinal)
            .ToArray();
        var selectionHash = StableHash.Of(context.SelectionKey);
        var selected = orderedRing.FirstOrDefault(entry => entry.Position >= selectionHash) ?? orderedRing[0];
        return ValueTask.FromResult(SelectionResult<TCandidate>.Selected(selected.Candidate.Candidate, Name));
    }

    private sealed record RingEntry(ulong Position, EvaluatedCandidate<TCandidate> Candidate);
}
