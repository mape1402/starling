namespace Starling;

/// <summary>Calculates the effective relative capacity for an eligible candidate.</summary>
public interface ICandidateWeightResolver<TContext, TCandidate>
{
    int GetWeight(TContext context, Candidate<TCandidate> candidate);
}
