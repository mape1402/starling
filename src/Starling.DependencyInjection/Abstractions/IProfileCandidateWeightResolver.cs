namespace Starling.DependencyInjection;

/// <summary>Calculates an effective candidate weight within one profile.</summary>
public interface IProfileCandidateWeightResolver<TProfile, TContext, TCandidate>
{
    int GetWeight(TContext context, Candidate<TCandidate> candidate);
}
