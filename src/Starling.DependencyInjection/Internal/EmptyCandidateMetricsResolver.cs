namespace Starling.DependencyInjection.Internal;

internal sealed class EmptyCandidateMetricsResolver<TProfile, TContext, TCandidate> : IProfileCandidateMetricsResolver<TProfile, TContext, TCandidate>
{
    public CandidateMetrics GetMetrics(TContext context, Candidate<TCandidate> candidate) => CandidateMetrics.Empty;
}
