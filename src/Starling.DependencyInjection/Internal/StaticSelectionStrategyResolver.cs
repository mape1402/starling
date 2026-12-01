namespace Starling.DependencyInjection.Internal;

internal sealed class StaticSelectionStrategyResolver<TProfile, TContext, TCandidate>(ISelectionStrategy<TContext, TCandidate> strategy)
    : ISelectionStrategyResolver<TProfile, TContext, TCandidate>
{
    public ISelectionStrategy<TContext, TCandidate> Resolve(TContext context, CandidateSet<TCandidate> candidateSet) => strategy;
}
