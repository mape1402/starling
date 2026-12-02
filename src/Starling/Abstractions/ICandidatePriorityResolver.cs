namespace Starling;

/// <summary>Calculates the failover priority for a candidate in one workload context.</summary>
public interface ICandidatePriorityResolver<TContext, TCandidate>
{
    int GetPriority(TContext context, Candidate<TCandidate> candidate);
}
