namespace Starling.DependencyInjection;

/// <summary>Resolves the strategy that applies to a profile invocation.</summary>
public interface ISelectionStrategyResolver<TProfile, TContext, TCandidate>
{
    ISelectionStrategy<TContext, TCandidate> Resolve(TContext context, CandidateSet<TCandidate> candidateSet);
}
