namespace Starling.DependencyInjection.Internal;

internal sealed class BaseCandidateWeightResolver<TProfile, TContext, TCandidate> : IProfileCandidateWeightResolver<TProfile, TContext, TCandidate>
{
    public int GetWeight(TContext context, Candidate<TCandidate> candidate) => candidate.BaseWeight;
}
