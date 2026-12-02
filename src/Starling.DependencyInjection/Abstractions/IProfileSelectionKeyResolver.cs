namespace Starling.DependencyInjection;

/// <summary>Builds the workload key used by affinity-based strategies within one configured profile.</summary>
public interface IProfileSelectionKeyResolver<TProfile, TContext, TCandidate>
{
    string Resolve(TContext context, CandidateSet<TCandidate> candidateSet);
}
