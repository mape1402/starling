namespace Starling.DependencyInjection.Internal;

internal sealed class BaseCandidatePriorityResolver<TProfile, TContext, TCandidate> : IProfileCandidatePriorityResolver<TProfile, TContext, TCandidate>
{
    public int GetPriority(TContext context, Candidate<TCandidate> candidate) => candidate.BasePriority;
}
