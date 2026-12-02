using Starling.Internal;

namespace Starling.Strategies;

/// <summary>Uses weighted rendezvous hashing to keep a workload key sticky while honoring capacity.</summary>
public sealed class RendezvousHashStrategy<TContext, TCandidate> : ISelectionStrategy<TContext, TCandidate>
{
    public string Name => "rendezvous-hash";

    public ValueTask<SelectionResult<TCandidate>> SelectAsync(SelectionContext<TContext, TCandidate> context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var selected = context.Candidates
            .Select(candidate => new ScoredCandidate(candidate, -Math.Log(StableHash.ToUnitInterval($"{context.SelectionKey}\u001F{candidate.Candidate.Id}")) / candidate.EffectiveWeight))
            .OrderBy(static scored => scored.Score)
            .ThenBy(static scored => scored.Candidate.Candidate.Id, StringComparer.Ordinal)
            .First()
            .Candidate
            .Candidate;

        return ValueTask.FromResult(SelectionResult<TCandidate>.Selected(selected, Name));
    }

    private sealed record ScoredCandidate(EvaluatedCandidate<TCandidate> Candidate, double Score);
}
