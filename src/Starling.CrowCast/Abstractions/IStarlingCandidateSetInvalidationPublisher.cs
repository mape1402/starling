namespace Starling.CrowCast;

/// <summary>Publishes advisory invalidations for dynamic candidate-set projections.</summary>
public interface IStarlingCandidateSetInvalidationPublisher
{
    ValueTask PublishAsync(StarlingCandidateSetInvalidated invalidation, CancellationToken cancellationToken = default);
}
