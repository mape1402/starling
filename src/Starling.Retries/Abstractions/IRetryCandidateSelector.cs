namespace Starling.Retries;

/// <summary>Selects a candidate for retry work and optionally holds a distributed reservation.</summary>
public interface IRetryCandidateSelector<TProfile, TContext, TCandidate>
{
    ValueTask<RetryCandidateSelection<TCandidate>> SelectAsync(
        TContext context,
        CancellationToken cancellationToken = default);
}
