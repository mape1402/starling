namespace Starling.DependencyInjection.Internal;

internal sealed class CandidateSetScopeSelectionKeyResolver<TProfile, TContext, TCandidate> : IProfileSelectionKeyResolver<TProfile, TContext, TCandidate>
{
    public string Resolve(TContext context, CandidateSet<TCandidate> candidateSet) => candidateSet.Scope;
}
