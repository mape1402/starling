namespace Starling;

/// <summary>Supplies application-owned observations for load-aware selection strategies.</summary>
public interface ICandidateMetricsResolver<TContext, TCandidate>
{
    CandidateMetrics GetMetrics(TContext context, Candidate<TCandidate> candidate);
}
