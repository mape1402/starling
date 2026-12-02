namespace Starling.DependencyInjection;

/// <summary>Supplies application-owned load observations within one configured profile.</summary>
public interface IProfileCandidateMetricsResolver<TProfile, TContext, TCandidate>
{
    CandidateMetrics GetMetrics(TContext context, Candidate<TCandidate> candidate);
}
