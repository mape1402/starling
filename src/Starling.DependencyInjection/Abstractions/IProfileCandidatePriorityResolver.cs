namespace Starling.DependencyInjection;

/// <summary>Calculates a candidate's failover priority within one configured profile.</summary>
public interface IProfileCandidatePriorityResolver<TProfile, TContext, TCandidate>
{
    int GetPriority(TContext context, Candidate<TCandidate> candidate);
}
