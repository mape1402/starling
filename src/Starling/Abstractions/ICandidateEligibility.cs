namespace Starling;

/// <summary>Determines whether a candidate can receive a specific workload.</summary>
public interface ICandidateEligibility<TContext, TCandidate>
{
    bool IsEligible(TContext context, Candidate<TCandidate> candidate);
}
