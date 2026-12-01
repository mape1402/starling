namespace Starling.DependencyInjection;

/// <summary>Determines whether a candidate can receive a workload within one profile.</summary>
public interface IProfileCandidateEligibility<TProfile, TContext, TCandidate>
{
    bool IsEligible(TContext context, Candidate<TCandidate> candidate);
}
